using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using QuanLyKTX.Controllers;
using QuanLyKTX.Data;
using QuanLyKTX.Models;
using QuanLyKTX.Services;

// The regression harness writes synthetic rows only to the acceptance copy.
const string database = "QuanLyKTX_SePayTest_Acceptance34";
const string connection = @"Server=TAIKONN\SQLEXPRESS;Database=QuanLyKTX_SePayTest_Acceptance34;Trusted_Connection=True;TrustServerCertificate=True";
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(connection).Options;
ApplicationDbContext Db() => new(options);
var settings = new SePayOptions { Enabled = true, Mode = "Test", AllowedDatabase = database,
    AccountNumber = "000000123456", AccountName = "KTX TEST ONLY", WebhookKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)) };
SePayPayments Service(ApplicationDbContext db) => new(db, Options.Create(settings));
var results = new List<object>();
void Check(string name, bool condition) { if (!condition) throw new Exception("FAIL: " + name); results.Add(new { name, passed = true }); Console.WriteLine("PASS " + name); }
await using var setup = Db();
if (setup.Database.GetDbConnection().Database != database) throw new Exception("Unexpected target database");
if ((await setup.Database.GetPendingMigrationsAsync()).Any())
    throw new Exception("Prepare the acceptance copy before running the regression harness.");
var run = Guid.NewGuid().ToString("N")[..10];
var room = new Apartment { Building = new Building { Code = "SP"+run, Name = "SePay test" }, ApartmentCode = "SP"+run, ApartmentType = "4", MaxOccupancy = 4 };
var one = new ResidentProfile { FullName = "Sinh vien SePay A", Apartment = room, Status = "Đang ở" };
var two = new ResidentProfile { FullName = "Sinh vien SePay B", Apartment = room, Status = "Đang ở" };
var outsider = new ResidentProfile { FullName = "Sinh vien khac phong" };
setup.AddRange(one, two, outsider); await setup.SaveChangesAsync();
async Task<Invoice> Invoice(string status = "Unpaid") {
    var invoice = new Invoice { InvoiceCode = "SP-"+Guid.NewGuid().ToString("N"), ResidentProfileId = one.Id, TotalAmount = 100000, Status = status };
    setup.Invoices.Add(invoice); await setup.SaveChangesAsync(); return invoice;
}
async Task<Payment?> Session(int invoiceId, int payer) { await using var db = Db(); return await Service(db).CreateSession(invoiceId, payer); }
long eventId = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
SePayWebhook Event(Payment? p, decimal amount = 100000) => new() { Id = Interlocked.Increment(ref eventId), Gateway = "TPBank", AccountNumber = settings.AccountNumber,
    TransferType = "in", TransferAmount = amount, Content = p?.MaThanhToan ?? "Khong co ma", ReferenceCode = "TEST-"+eventId };
async Task Send(SePayWebhook input) { await using var db = Db(); await Service(db).Receive(input); }
async Task<string> InvoiceStatus(int id) { await using var db=Db();return await db.Invoices.Where(x=>x.Id==id).Select(x=>x.Status).SingleAsync(); }
async Task<int> SuccessCount(int id) { await using var db=Db();return await db.Payments.CountAsync(x=>x.InvoiceId==id && x.Status=="Success"); }
async Task<string> ReceiptStatus(long id) { await using var db=Db();return await db.GiaoDichDoiSoats.Where(x=>x.MaGiaoDichSePay==id && x.MoiTruong=="Test").Select(x=>x.TrangThai).SingleAsync(); }
async Task<bool> Rejected(int invoiceId) { try { await Session(invoiceId,one.Id); return false; } catch(InvalidOperationException) { return true; } }

Check("options require a secret and correct API-key authentication", settings.Authenticate("Apikey "+settings.WebhookKey) && !settings.Authenticate("Apikey incorrect") && !settings.Authenticate(null));
settings.AuthenticationMode="Hmac";
var raw=System.Text.Encoding.UTF8.GetBytes("{\"content\":\"Nội dung thử\", \"id\":1}");
var now=DateTimeOffset.UtcNow;
string Signature(string timestamp,byte[] body) => "sha256="+Convert.ToHexString(HMACSHA256.HashData(System.Text.Encoding.UTF8.GetBytes(settings.WebhookKey),System.Text.Encoding.UTF8.GetBytes(timestamp+".").Concat(body).ToArray())).ToLowerInvariant();
var timestamp=now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
Check("HMAC verifies original UTF-8 bytes and rejects changed payload",settings.AuthenticateSignature(timestamp,Signature(timestamp,raw),raw,now) && !settings.AuthenticateSignature(timestamp,Signature(timestamp,raw),System.Text.Encoding.UTF8.GetBytes("{}"),now));
var oldTimestamp=(now.ToUnixTimeSeconds()-301).ToString();var futureTimestamp=(now.ToUnixTimeSeconds()+301).ToString();
Check("HMAC rejects expired and future signed requests",!settings.AuthenticateSignature(oldTimestamp,Signature(oldTimestamp,raw),raw,now) && !settings.AuthenticateSignature(futureTimestamp,Signature(futureTimestamp,raw),raw,now));
Check("HMAC rejects malformed signature and timestamp",!settings.AuthenticateSignature(timestamp,"sha256="+new string('z',64),raw,now) && !settings.AuthenticateSignature("invalid",Signature(timestamp,raw),raw,now));
Check("HMAC mode cannot fall back to API-key authentication",!settings.Authenticate("Apikey "+settings.WebhookKey));
settings.AuthenticationMode="ApiKey";
Check("ambiguous/partial payment codes are not guessed", SePayPayments.ExtractCode(new() { Content="KTXT0123456789ABCDEF KTXT1111111111111111" })==null && SePayPayments.ExtractCode(new(){ Content="XKTXT0123456789ABCDEF" })==null);
var inv=await Invoice(); var payment=(await Session(inv.Id,one.Id))!;
Check("QR session is pending, does not settle invoice",payment.Status=="Pending" && await InvoiceStatus(inv.Id)=="Unpaid");
Check("repeated session creation reuses token", (await Session(inv.Id,one.Id))!.Id==payment.Id);
Check("unrelated student cannot create session", await Session(inv.Id,outsider.Id)==null);
var correct=Event(payment);await Send(correct);
Check("exact authenticated receipt settles once",await InvoiceStatus(inv.Id)=="Paid" && await SuccessCount(inv.Id)==1 && await ReceiptStatus(correct.Id)=="ThanhCong");
await Send(correct);
Check("same transaction retry is idempotent",await SuccessCount(inv.Id)==1 && await setup.GiaoDichDoiSoats.CountAsync(x=>x.MaGiaoDichSePay==correct.Id)==1);
var extra=Event(payment);await Send(extra);
Check("second real transaction after settlement needs review",await ReceiptStatus(extra.Id)=="CanDoiSoat" && await SuccessCount(inv.Id)==1);
Check("paid and cancelled invoices reject QR creation",await Rejected(inv.Id) && await Rejected((await Invoice("Cancelled")).Id));

foreach(var delta in new[]{-1m,1m}) {
    var i=await Invoice(); var p=(await Session(i.Id,one.Id))!;var e=Event(p,100000+delta);await Send(e);
    Check(delta<0?"underpayment is review, not success":"overpayment is review, not success",await ReceiptStatus(e.Id)=="CanDoiSoat" && await InvoiceStatus(i.Id)=="Unpaid" && await SuccessCount(i.Id)==0);
}
var unknown=Event(null);await Send(unknown);
Check("missing code is retained for review",await ReceiptStatus(unknown.Id)=="CanDoiSoat");
var wrongInv=await Invoice();var wrongPayment=(await Session(wrongInv.Id,one.Id))!;
var wrongAccount=Event(wrongPayment);wrongAccount.AccountNumber="999999999999";await Send(wrongAccount);
Check("wrong recipient account is never credited",await InvoiceStatus(wrongInv.Id)=="Unpaid" && await ReceiptStatus(wrongAccount.Id)=="CanDoiSoat");
var wrongBank=Event(wrongPayment);wrongBank.Gateway="OtherBank";await Send(wrongBank);
Check("wrong gateway is never credited",await InvoiceStatus(wrongInv.Id)=="Unpaid" && await ReceiptStatus(wrongBank.Id)=="CanDoiSoat");
var outgoing=Event(wrongPayment);outgoing.TransferType="out";await Send(outgoing);
Check("outgoing transaction is ignored",await ReceiptStatus(outgoing.Id)=="BoQua" && await InvoiceStatus(wrongInv.Id)=="Unpaid");
var liveCode=Event(wrongPayment);liveCode.Content="KTXL0123456789ABCDEF";await Send(liveCode);
Check("live token is not matched in test environment",await ReceiptStatus(liveCode.Id)=="CanDoiSoat" && await InvoiceStatus(wrongInv.Id)=="Unpaid");

var holdResident=new ResidentProfile{FullName="SePay hold",Status="Chờ thanh toán",Apartment=room};
var request=new StudentRequestForm{ResidentProfile=holdResident,Title="Test hold",Content="Test",FormType="Đăng ký phòng"};
setup.Add(request);await setup.SaveChangesAsync();
var hold=new Invoice{InvoiceCode="HOLD-"+run,ResidentProfile=holdResident,RoomRegistrationRequest=request,TotalAmount=100000,DueDate=DateTime.Now.AddMinutes(30)};
setup.Add(hold);await setup.SaveChangesAsync();var hp=(await Session(hold.Id,holdResident.Id))!;
hold.DueDate=DateTime.Now.AddMinutes(-1);await setup.SaveChangesAsync();var late=Event(hp);await Send(late);
Check("payment after room hold deadline goes to review",await ReceiptStatus(late.Id)=="CanDoiSoat" && await InvoiceStatus(hold.Id)=="Unpaid");

var concurrentInv=await Invoice();var concurrentPayment=(await Session(concurrentInv.Id,one.Id))!;
var duplicateEvent=Event(concurrentPayment);
await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Send(duplicateEvent)));
Check("six concurrent retries settle one transaction once",await SuccessCount(concurrentInv.Id)==1 && await setup.GiaoDichDoiSoats.CountAsync(x=>x.MaGiaoDichSePay==duplicateEvent.Id)==1);
var racingInv=await Invoice();var racingPayment=(await Session(racingInv.Id,one.Id))!;var first=Event(racingPayment);var second=Event(racingPayment);
await Task.WhenAll(Send(first),Send(second));
Check("two different simultaneous receipts cannot double-credit invoice",await SuccessCount(racingInv.Id)==1 && new[]{await ReceiptStatus(first.Id),await ReceiptStatus(second.Id)}.Order().SequenceEqual(new[]{"CanDoiSoat","ThanhCong"}));
var sessionInv=await Invoice();var sessions=await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Session(sessionInv.Id,one.Id)));
Check("six concurrent checkout submissions reuse one session",sessions.Select(x=>x!.Id).Distinct().Count()==1);

var reading=new UtilityReading{Apartment=room,Period=new DateOnly(2026,12,1),OldElectricity=1,NewElectricity=2,OldWater=1,NewWater=2};setup.Add(reading);await setup.SaveChangesAsync();
var shared=new Invoice{InvoiceCode="SHARED-"+run,ResidentProfileId=one.Id,UtilityReading=reading,TotalAmount=100000};setup.Add(shared);await setup.SaveChangesAsync();
var p1=(await Session(shared.Id,one.Id))!;var p2=(await Session(shared.Id,two.Id))!;
Check("roommate can open separate payer session for shared utility bill",p1.Id!=p2.Id && p2.PayerResidentProfileId==two.Id);
await Task.WhenAll(Send(Event(p1)),Send(Event(p2)));
Check("two roommates paying concurrently credit shared bill only once",await SuccessCount(shared.Id)==1);

var cashInvoice=await Invoice();var cashSession=(await Session(cashInvoice.Id,one.Id))!;
async Task<IActionResult> Cash(int id) {
    await using var db=Db();
    return await new QuanLyKTX.Areas.Admin.Controllers.PaymentController(db).Create(new Payment {InvoiceId=id,Status="Success",PaymentMethod="Cash",Amount=1});
}
var cashReceipt=Event(cashSession);await Task.WhenAll(Send(cashReceipt),Cash(cashInvoice.Id));
Check("manual counter payment racing webhook credits invoice once",await SuccessCount(cashInvoice.Id)==1 && await InvoiceStatus(cashInvoice.Id)=="Paid");
Check("manual retry cannot create second successful payment",await Cash(cashInvoice.Id) is ConflictObjectResult && await SuccessCount(cashInvoice.Id)==1);

var webhook=new SePayWebhookController(Service(setup),NullLogger<SePayWebhookController>.Instance){ControllerContext=new ControllerContext{HttpContext=new DefaultHttpContext()}};
Check("webhook rejects missing credentials",await webhook.Receive("test",Event(null),default) is UnauthorizedResult);
webhook.Request.Headers.Authorization="Apikey "+settings.WebhookKey;
Check("webhook rejects wrong environment route",await webhook.Receive("live",Event(null),default) is ObjectResult{StatusCode:503});
Check("webhook validates malformed amount",await webhook.Receive("test",Event(null,-1),default) is BadRequestObjectResult);
var controllerEvent=Event(null);var controllerResult=await webhook.Receive("test",controllerEvent,default);
Check("durably recorded mismatch acknowledges provider with HTTP 201",controllerResult is ObjectResult{StatusCode:201} && await ReceiptStatus(controllerEvent.Id)=="CanDoiSoat");

var partialLease = new ResidenceContract
{
    ContractNumber = "TEST-PRORATE", StartDate = new DateOnly(2024, 2, 15),
    EndDate = new DateOnly(2024, 4, 10), MonthlyPrice = 900000m
};
var leap = MonthlyBilling.Create(partialLease, new DateOnly(2024, 2, 29));
Check("leap February prorates 15 included days over 29 and rounds to VND",
    leap.TotalAmount == 465517m && leap.ChiTietHoaDons.Single().ThanhTien == leap.TotalAmount);
Check("full contract month keeps signed price",
    MonthlyBilling.Create(partialLease, new DateOnly(2024, 3, 1)).TotalAmount == 900000m);
Check("scheduled last month uses inclusive last day",
    MonthlyBilling.Create(partialLease, new DateOnly(2024, 4, 1)).TotalAmount == 300000m);
Check("confirmed early checkout limits charge to actual handover date",
    MonthlyBilling.Create(partialLease, new DateOnly(2024, 3, 1), new DateOnly(2024, 3, 10)).TotalAmount == 290323m);
var oneDay = new ResidenceContract
{
    StartDate = new DateOnly(2025, 2, 28), EndDate = new DateOnly(2025, 3, 2), MonthlyPrice = 140m
};
Check("one day at non-leap February boundary is billable",
    MonthlyBilling.Create(oneDay, oneDay.StartDate).TotalAmount == 5m);

// A separate synthetic account/invoice is left unpaid for an interactive demo.
var user=await setup.Set<IdentityUser>().SingleOrDefaultAsync(x=>x.UserName=="sepay.student");
if(user==null){user=new IdentityUser{UserName="sepay.student",NormalizedUserName="SEPAY.STUDENT",SecurityStamp=Guid.NewGuid().ToString()};user.PasswordHash=new PasswordHasher<IdentityUser>().HashPassword(user,"Portal@2026!");setup.Set<IdentityUser>().Add(user);await setup.SaveChangesAsync();}
var role=await setup.Roles.SingleOrDefaultAsync(x=>x.Name=="User");if(role==null){role=new IdentityRole("User"){NormalizedName="USER"};setup.Roles.Add(role);await setup.SaveChangesAsync();}
if(!await setup.UserRoles.AnyAsync(x=>x.UserId==user.Id && x.RoleId==role.Id)){setup.UserRoles.Add(new IdentityUserRole<string>{UserId=user.Id,RoleId=role.Id});await setup.SaveChangesAsync();}
var demoResident=await setup.ResidentProfiles.SingleOrDefaultAsync(x=>x.UserId==user.Id);
if(demoResident==null){demoResident=new ResidentProfile{UserId=user.Id,FullName="Nguyễn Minh Anh",StudentCode="2480601001",Status="Đang ở",Apartment=room};setup.Add(demoResident);await setup.SaveChangesAsync();}
var demoInvoice=new Invoice{InvoiceCode="DEMO-SEPAY-"+run,ResidentProfile=demoResident,TotalAmount=10000,DueDate=DateTime.Now.AddDays(10),Description="Khoản thu dùng thử đối soát SePay; không chuyển tiền thật"};setup.Add(demoInvoice);await setup.SaveChangesAsync();
foreach(var account in new[]{("sepay.other","User"),("sepay.staff","Technician")}) {
    var identity=await setup.Set<IdentityUser>().SingleOrDefaultAsync(x=>x.UserName==account.Item1);
    if(identity==null){identity=new IdentityUser{UserName=account.Item1,NormalizedUserName=account.Item1.ToUpperInvariant(),SecurityStamp=Guid.NewGuid().ToString()};identity.PasswordHash=new PasswordHasher<IdentityUser>().HashPassword(identity,"Portal@2026!");setup.Set<IdentityUser>().Add(identity);await setup.SaveChangesAsync();}
    var identityRole=await setup.Roles.SingleOrDefaultAsync(x=>x.Name==account.Item2);
    if(identityRole==null){identityRole=new IdentityRole(account.Item2){NormalizedName=account.Item2.ToUpperInvariant()};setup.Roles.Add(identityRole);await setup.SaveChangesAsync();}
    if(!await setup.UserRoles.AnyAsync(x=>x.UserId==identity.Id && x.RoleId==identityRole.Id)){setup.UserRoles.Add(new IdentityUserRole<string>{UserId=identity.Id,RoleId=identityRole.Id});await setup.SaveChangesAsync();}
    if(account.Item1=="sepay.other" && !await setup.ResidentProfiles.AnyAsync(x=>x.UserId==identity.Id)){setup.ResidentProfiles.Add(new ResidentProfile{UserId=identity.Id,FullName="Sinh viên khác phòng"});await setup.SaveChangesAsync();}
}
var reportName = Environment.GetEnvironmentVariable("SEPAY_CHECK_REPORT_VARIANT") == "Prorata"
    ? "Prorata_SePay.json" : "Acceptance34_SePay.json";
var output = Path.GetFullPath(Path.Combine("docs", "verification", reportName));Directory.CreateDirectory(Path.GetDirectoryName(output)!);
await File.WriteAllTextAsync(output,JsonSerializer.Serialize(new{database,run,executedAt=DateTimeOffset.Now,passed=results.Count,results,demoInvoiceId=demoInvoice.Id},new JsonSerializerOptions{WriteIndented=true}));
Console.WriteLine($"Passed {results.Count} checks. Report: {output}");
