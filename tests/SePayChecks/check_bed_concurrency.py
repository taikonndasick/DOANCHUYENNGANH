"""Run two-admin bed conflicts on the dedicated restored SQL Server copy."""
from concurrent.futures import ThreadPoolExecutor
from datetime import datetime
import html
from http.cookiejar import CookieJar
import json
import os
from pathlib import Path
import re
import socket
import subprocess
from threading import Barrier
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlencode
from urllib.request import build_opener, HTTPCookieProcessor, ProxyHandler
import uuid

ROOT = Path(__file__).resolve().parents[2]
SERVER = r"TAIKONN\SQLEXPRESS"
DATABASE = "QuanLyKTX_SePayTest_BedRace34"
PORT = 5307
BASE = f"http://127.0.0.1:{PORT}"
REPORT = ROOT / "docs" / "verification" / "KiemThuTranhChapGiuong34.json"


def sql(query):
    output = subprocess.check_output(
        ["sqlcmd", "-S", SERVER, "-d", DATABASE, "-E", "-C", "-b", "-I", "-h", "-1",
         "-W", "-s", "|", "-f", "65001", "-Q", f"SET NOCOUNT ON; IF DB_NAME() <> N'{DATABASE}' "
         "THROW 51000, 'Wrong database', 1; " + query],
        timeout=40,
    )
    return output.decode("utf-8-sig").strip().splitlines()


def client():
    return build_opener(ProxyHandler({}), HTTPCookieProcessor(CookieJar()))


def request(session, path, data=None):
    content = urlencode(data).encode() if data is not None else None
    try:
        with session.open(BASE + path, content, timeout=35) as response:
            return response.status, html.unescape(response.read().decode()), response.url
    except HTTPError as error:
        return error.code, html.unescape(error.read().decode()), error.url


def csrf(body):
    for tag in re.findall(r'<input\b[^>]+>', body):
        if 'name="__RequestVerificationToken"' in tag:
            return re.search(r'value="([^"]+)"', tag)[1]
    raise AssertionError("Missing anti-forgery token")


def login(username):
    session = client()
    status, body, _ = request(session, "/Auth/Login")
    assert status == 200
    status, _, url = request(session, "/Auth/Login", {
        "Username": username, "Password": "Admin@123", "__RequestVerificationToken": csrf(body),
    })
    assert status == 200 and "/Auth/Login" not in url, (status, url)
    return session


def second_admin():
    username = "bedrace-" + uuid.uuid4().hex[:8]
    sql(f"""
        SET XACT_ABORT ON;
        BEGIN TRAN;
        DECLARE @id nvarchar(450) = CONVERT(nvarchar(36), NEWID());
        INSERT dbo.AspNetUsers(Id, UserName, NormalizedUserName, PasswordHash,
            SecurityStamp, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
        SELECT @id, N'{username}', UPPER(N'{username}'), PasswordHash, CONVERT(nvarchar(36), NEWID()),
            1, 1, 0, 1, 0 FROM dbo.AspNetUsers WHERE NormalizedUserName = N'ADMIN';
        IF @@ROWCOUNT <> 1 THROW 51000, 'Test admin missing', 1;
        INSERT dbo.AspNetUserRoles(UserId, RoleId) SELECT @id, Id FROM dbo.AspNetRoles WHERE Name = N'Admin';
        IF @@ROWCOUNT <> 1 THROW 51000, 'Test admin role missing', 1;
        COMMIT;
    """)
    return username


def fixture():
    code = "RC-" + uuid.uuid4().hex[:8]
    room, bed, period = map(int, sql(f"""
        SET XACT_ABORT ON;
        BEGIN TRAN;
        INSERT dbo.Buildings(Code,Name,AllowedGender,Status) VALUES(N'{code}',N'Bed Race',N'Nam',N'Active');
        DECLARE @building int=SCOPE_IDENTITY();
        INSERT dbo.Apartments(BuildingId,ApartmentCode,ApartmentType,MaxOccupancy,CurrentOccupancy,RoomPrice,Status)
        VALUES(@building,N'{code}',N'2',2,1,25000,N'Còn chỗ');
        DECLARE @room int=SCOPE_IDENTITY();
        INSERT dbo.Giuongs(MaPhong,SoGiuong,TrangThai) VALUES(@room,N'1',N'Het');
        DECLARE @occupied int=SCOPE_IDENTITY();
        INSERT dbo.Giuongs(MaPhong,SoGiuong,TrangThai) VALUES(@room,N'2',N'Trong');
        DECLARE @bed int=SCOPE_IDENTITY();
        INSERT dbo.ResidentProfiles(FullName,Status,ApartmentId,CreatedAt) VALUES(N'Fixture occupant',N'Đang ở',@room,GETDATE());
        DECLARE @resident int=SCOPE_IDENTITY();
        INSERT dbo.ResidenceContracts(ContractNumber,ResidentProfileId,ApartmentId,MaGiuong,StartDate,EndDate,MonthlyPrice,Deposit,Status)
        VALUES(N'{code}',@resident,@room,@occupied,CONVERT(date,GETDATE()),EOMONTH(GETDATE(),2),25000,0,N'Active');
        INSERT dbo.RegistrationPeriods(Name,Purpose,OpensAt,ClosesAt,ResidenceStart,ResidenceEnd)
        VALUES(N'{code}',N'Residence',DATEADD(day,-1,GETDATE()),DATEADD(day,3,GETDATE()),
               CONVERT(date,GETDATE()),EOMONTH(GETDATE(),2));
        DECLARE @period int=SCOPE_IDENTITY();
        COMMIT;
        SELECT @room,@bed,@period;
    """)[0].split("|"))
    applicants = []
    for seat in range(2):
        username = f"{code}-{seat}"
        identity = uuid.uuid4()
        digits = str(identity.int).zfill(39)
        number = "268060" + digits[-4:]
        card = "9" + digits[-11:]
        applicants.append(int(sql(f"""
            SET XACT_ABORT ON;
            BEGIN TRAN;
            INSERT dbo.AspNetUsers(Id,UserName,NormalizedUserName,SecurityStamp,EmailConfirmed,
                  PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount,LockoutEnd)
            VALUES(N'{identity}',N'{username}',UPPER(N'{username}'),CONVERT(nvarchar(36),NEWID()),
                   0,0,0,1,0,DATEADD(day,10,SYSDATETIMEOFFSET()));
            INSERT dbo.StudentRegistrations(UserId,Username,StudentCode,FullName,DateOfBirth,Gender,
               NationalId,PhoneNumber,Email,Address,ClassName,Faculty,BankAccountNumber,BankName,
               SubmittedAt,Status,MaDotDangKy,MaPhongMongMuon)
            VALUES(N'{identity}',N'{username}',N'{number}',N'{username}',CONVERT(date,'2007-05-15'),
               N'Nam',N'{card}',N'0{digits[-9:]}',N'{username}@example.test',N'Synthetic address',
               N'26TEST',N'CNTT',N'0000000000',N'Test',GETDATE(),N'Chờ duyệt',{period},{room});
            DECLARE @registration int=SCOPE_IDENTITY();
            COMMIT;
            SELECT @registration;
        """)[0]))
    return code, room, bed, period, applicants


def room_view(session, code, occupancy, slots):
    status, body, _ = request(session, "/Admin/Room/Index")
    row = next((row for row in re.findall(r"<tr\b.*?</tr>", body, re.S) if code in row), "")
    assert status == 200 and occupancy in row and f">{slots} slot</span>" in row, (status, row[:900])


def run_race(sessions, admin_names, same_application):
    code, room, bed, period, applicants = fixture()
    targets = [applicants[0], applicants[0] if same_application else applicants[1]]
    gate = Barrier(2)
    forms = []
    for session, target in zip(sessions, targets):
        room_view(session, code, "1/2", 1)
        status, body, _ = request(session, f"/Admin/RegistrationRequest/Details/{target}")
        options = re.search(r'<select\b[^>]*name="maGiuong"[^>]*>(.*?)</select>', body, re.S)
        assert status == 200 and options and re.findall(r'<option\b[^>]*value="(\d+)"', options[1]) == [str(bed)]
        forms.append({"id": target, "maGiuong": bed, "periodId": period, "__RequestVerificationToken": csrf(body)})

    def approve(session, form):
        gate.wait(timeout=5)
        start = time.perf_counter()
        status, body, _ = request(session, "/Admin/RegistrationRequest/Approve", form)
        finish = time.perf_counter()
        message = next((line.strip() for line in body.splitlines() if any(
            phrase in line for phrase in ("Có lỗi xảy ra khi duyệt", "đã được xử lý bởi quản lý khác",
                                          "Cần chọn giường hợp lệ", "Giường đã được phân",
                                          "Đã duyệt hồ sơ, kích hoạt", "Dữ liệu vừa được xử lý",
                                          "Phòng không còn chỗ trống")
        )), "")
        return {"status": status, "message": re.sub(r"<[^>]+>", "", message).strip(),
                "start": start, "finish": finish}

    with ThreadPoolExecutor(max_workers=2) as executor:
        pending = [executor.submit(approve, session, form) for session, form in zip(sessions, forms)]
        responses = [result.result() for result in pending]
    overlap = min(item["finish"] for item in responses) - max(item["start"] for item in responses)
    assert overlap > 0, responses

    evidence = sql(f"""
        SELECT a.CurrentOccupancy, a.Status, b.TrangThai,
          (SELECT COUNT(*) FROM dbo.ResidenceContracts WHERE MaGiuong={bed} AND Status IN(N'Draft',N'Active')),
          (SELECT COUNT(*) FROM dbo.ResidenceContracts WHERE ApartmentId={room} AND Status=N'Active'),
          (SELECT COUNT(*) FROM dbo.Invoices i JOIN dbo.ResidenceContracts c ON c.Id=i.ResidenceContractId
             WHERE c.MaGiuong={bed} AND i.InvoiceKind=N'TienPhong' AND i.Status=N'Unpaid'),
          (SELECT COUNT(*) FROM dbo.ResidenceContracts c JOIN dbo.StudentRequestForms f ON f.Id=c.RoomRegistrationRequestId
             WHERE c.MaGiuong={bed} AND f.FormType=N'Đăng ký phòng')
        FROM dbo.Apartments a JOIN dbo.Giuongs b ON b.MaPhong=a.Id WHERE a.Id={room} AND b.MaGiuong={bed};
        SELECT r.Id,r.Status,COALESCE(u.UserName,N'-'),
          (SELECT COUNT(*) FROM dbo.ResidentProfiles p WHERE p.UserId=r.UserId),
          (SELECT COUNT(*) FROM dbo.Invoices i JOIN dbo.ResidentProfiles p ON p.Id=i.ResidentProfileId WHERE p.UserId=r.UserId)
        FROM dbo.StudentRegistrations r LEFT JOIN dbo.AspNetUsers u ON u.Id=r.ReviewedByUserId
        WHERE r.Id IN ({applicants[0]},{applicants[1]}) ORDER BY r.Id;
    """)
    summary, *applications = [row.split("|") for row in evidence]
    assert summary == ["2", "Đã đầy", "GiuCho", "1", "1", "1", "1"], (summary, responses)
    approved = [row for row in applications if row[1] == "Đã duyệt"]
    waiting = [row for row in applications if row[1] == "Chờ duyệt"]
    assert len(approved) == len(waiting) == 1, (applications, responses)
    winner = approved[0]
    assert winner[2] in admin_names and winner[3:] == ["1", "1"], applications
    assert waiting[0][2:] == ["-", "0", "0"], applications
    if same_application:
        assert winner[0] == str(applicants[0])
    loser_response = responses[1 - admin_names.index(winner[2])]
    for session in sessions:
        room_view(session, code, "2/2", 0)
    result = {
        "case": "TCĐT-02" if same_application else "TCĐT-01",
        "room": code, "bedId": bed, "applicationsSent": targets,
        "occupancyBefore": "1/2", "occupancyAfter": "2/2", "bedStatusAfter": "GiuCho",
        "linkedContracts": 1, "unpaidInvoices": 1, "registrationForms": 1,
        "winner": winner[2], "approvedApplication": int(winner[0]), "pendingApplication": int(waiting[0][0]),
        "httpStatus": [item["status"] for item in responses], "loserMessage": loser_response["message"],
        "requestOverlapMs": round(overlap * 1000, 2),
    }
    print(json.dumps(result, ensure_ascii=True), flush=True)
    assert (loser_response["status"] == 409 and loser_response["message"]) or (
        loser_response["status"] == 200 and "đã được xử lý bởi quản lý khác" in loser_response["message"]
    ), loser_response
    return result


def main():
    with socket.socket() as probe:
        assert probe.connect_ex(("127.0.0.1", PORT)) != 0, "Test port already in use"
    sql("SELECT DB_NAME();")
    settings = os.environ.copy()
    settings.update(
        ASPNETCORE_ENVIRONMENT="Development",
        ConnectionStrings__DefaultConnection=f"Server={SERVER};Database={DATABASE};Trusted_Connection=True;TrustServerCertificate=True",
        SePay__Enabled="false",
        Gemini__Enabled="false",
        Logging__LogLevel__Default="Warning",
    )
    assembly = ROOT / "bin" / "Release" / "net8.0" / "QuanLyKTX.dll"
    if "BED_RACE_BUILD" in os.environ:
        assembly = Path(os.environ["BED_RACE_BUILD"]) / assembly.name
    log_path = ROOT.parent / "ktx-bed-concurrency-temp.log"
    with log_path.open("w", encoding="utf-8") as log:
        process = subprocess.Popen(["dotnet", str(assembly), "--urls", BASE],
                                   cwd=ROOT, env=settings, stdout=log, stderr=subprocess.STDOUT)
        try:
            for _ in range(60):
                assert process.poll() is None, f"App exited. See {log_path}"
                try:
                    if request(client(), "/Auth/Login")[0] == 200:
                        break
                except URLError:
                    time.sleep(0.5)
            else:
                raise TimeoutError(f"Test app did not start. See {log_path}")
            names = ["admin", second_admin()]
            sessions = [login(name) for name in names]
            results = [run_race(sessions, names, same) for same in (False, True) for _ in range(5)]
        finally:
            process.terminate()
            process.wait(timeout=15)
    REPORT.parent.mkdir(parents=True, exist_ok=True)
    REPORT.write_text(json.dumps({"recordedAt": datetime.now().astimezone().isoformat(),
                                "database": DATABASE, "runs": results}, ensure_ascii=False, indent=2) + "\n",
                      encoding="utf-8")


if __name__ == "__main__":
    main()
