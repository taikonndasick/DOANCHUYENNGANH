
import calendar
import datetime as dt
from decimal import Decimal, ROUND_HALF_UP
import html
import json
import re
import subprocess
import time
import uuid


def sql(query):
    result = subprocess.run(
        ["sqlcmd", "-S", r"TAIKONN\SQLEXPRESS", "-d", "QuanLyKTX_SePayTest_Acceptance34",
         "-E", "-C", "-b", "-I", "-h", "-1", "-W", "-s", "|", "-f", "65001",
         "-Q", "SET NOCOUNT ON; IF DB_NAME() <> N'QuanLyKTX_SePayTest_Acceptance34' "
               "THROW 51000, 'Wrong database', 1; " + query],
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=35,
    )
    output = result.stdout.decode("utf-8-sig").strip()
    if result.returncode:
        raise RuntimeError(output)
    return output.splitlines()


def run(check, client, request, post, token, login, webhook, admin):
    prior_month = dt.date.today().replace(day=1) - dt.timedelta(days=1)
    first_amount = int((Decimal(25000) * (prior_month.day - 14) / prior_month.day).quantize(Decimal("1"), rounding=ROUND_HALF_UP))
    today = dt.date.today()
    days_this_month = calendar.monthrange(today.year, today.month)[1]
    final_amount = int((Decimal(25000) * today.day / days_this_month).quantize(Decimal("1"), rounding=ROUND_HALF_UP))
    run_id = uuid.uuid4().hex[:9]
    username = "ac34-" + run_id
    password = "Local-Acceptance!29"
    room_id, bed_id, period_id = map(int, sql(f"""
        SET XACT_ABORT ON;
        BEGIN TRAN;
        INSERT dbo.Buildings(Code, Name, AllowedGender, Status)
        VALUES (N'{username}',N'Acceptance residence',N'Nam',N'Active');
        DECLARE @building int=SCOPE_IDENTITY();
        INSERT dbo.Apartments(BuildingId,ApartmentCode,ApartmentType,MaxOccupancy,CurrentOccupancy,RoomPrice,Status)
        VALUES (@building,N'{username}',N'2',2,0,25000,N'Còn chỗ');
        DECLARE @room int=SCOPE_IDENTITY();
        INSERT dbo.Giuongs(MaPhong,SoGiuong,TrangThai) VALUES (@room,N'1',N'Trong');
        DECLARE @bed int=SCOPE_IDENTITY();
        INSERT dbo.RegistrationPeriods(Name,Purpose,OpensAt,ClosesAt,ResidenceStart,ResidenceEnd)
        VALUES (N'{username}',N'Residence',DATEADD(day,-1,GETDATE()),DATEADD(day,3,GETDATE()),
            CONVERT(date,'{prior_month.replace(day=15)}'),EOMONTH(GETDATE(),2));
        DECLARE @period int=SCOPE_IDENTITY();
        COMMIT;
        SELECT @room,@bed,@period;
    """)[0].split("|"))

    applicant = client()
    status, body, _, _ = request(applicant, "/Auth/Register")
    check("registration page shows the test room and period", status == 200 and username in body)
    csrf = token(body)
    digits = str(int(run_id, 16)).zfill(11)
    fields = {
        "__RequestVerificationToken": csrf, "MaDotDangKy": period_id, "MaPhongMongMuon": room_id,
        "Username": username, "Password": password, "ConfirmPassword": password,
        "StudentCode": "268060" + digits[-4:], "FullName": "Acceptance Student " + run_id,
        "DateOfBirth": "2007-05-15", "Gender": "Nam", "NationalId": "9" + digits,
        "PhoneNumber": "0" + digits[-9:], "Email": username + "@example.test",
        "Address": "Synthetic address", "ClassName": "26AC34", "Faculty": "CNTT",
        "BankAccountNumber": "0000000000", "BankName": "Synthetic bank",
    }
    boundary = "acceptance-" + run_id
    parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"\r\n\r\n{value}\r\n'
             for name, value in fields.items()]
    for name in ("CitizenIdFile", "HealthInsuranceFile", "AdmissionProofFile", "PortraitPhotoFile"):
        parts.append(f'--{boundary}\r\nContent-Disposition: form-data; name="{name}"; filename="synthetic.pdf"\r\n'
                     'Content-Type: application/pdf\r\n\r\n%PDF-1.4\r\nSynthetic fixture only\r\n')
    parts.append(f"--{boundary}--\r\n")
    status, body, _, _ = request(applicant, "/Auth/Register", "".join(parts).encode(),
                                  {"Content-Type": "multipart/form-data; boundary=" + boundary})
    rows = sql(f"SELECT r.Id, (SELECT COUNT(*) FROM dbo.StudentRegistrationDocuments d WHERE d.StudentRegistrationId=r.Id), "
               f"CASE WHEN r.Status=N'Chờ duyệt' THEN 1 ELSE 0 END FROM dbo.StudentRegistrations r WHERE Username=N'{username}';")
    check("online registration stores pending application and four documents",
          status == 200 and len(rows) == 1 and rows[0].endswith("|4|1"))
    request_id = int(rows[0].split("|")[0])

    detail = request(admin, f"/Admin/RegistrationRequest/Details/{request_id}")
    check("admin sees the submitted application", detail[0] == 200 and username in detail[1])
    post(admin, "/Admin/RegistrationRequest/Approve", {"id": request_id, "maGiuong": bed_id,
         "periodId": period_id, "__RequestVerificationToken": token(detail[1])})
    contracts = sql(f"""
        SELECT c.Id,i.Id,CASE WHEN b.TrangThai = N'GiuCho' AND i.Status = N'Unpaid'
            AND r.Status=N'Chờ thanh toán' AND i.TotalAmount={first_amount} AND a.CurrentOccupancy=1
            THEN 1 ELSE 0 END
        FROM dbo.ResidenceContracts c JOIN dbo.ResidentProfiles r ON r.Id=c.ResidentProfileId
        JOIN dbo.Invoices i ON i.ResidenceContractId=c.Id JOIN dbo.Giuongs b ON b.MaGiuong=c.MaGiuong
        JOIN dbo.Apartments a ON a.Id=c.ApartmentId WHERE b.MaGiuong={bed_id};
    """)
    check("approval reserves exactly one bed and creates an unpaid prorated first-month invoice",
          len(contracts) == 1 and contracts[0].endswith("|1"))
    contract_id, invoice_id, _ = map(int, contracts[0].split("|"))
    student = login(username, password)

    invoice_page = request(student, f"/User/Invoice/Details/{invoice_id}")
    result = post(student, "/User/BankPayment/Create", {"invoiceId": invoice_id,
                 "__RequestVerificationToken": token(invoice_page[1])})
    code = re.search(r"KTXT[A-F0-9]{16}", result[1])
    check("new student's first-month invoice opens a SePay test session", result[0] == 200 and code is not None)
    event = {"id": time.time_ns() // 1000, "gateway": "TPBank", "accountNumber": "000000123456",
             "transferType": "in", "transferAmount": first_amount, "content": code.group(),
             "referenceCode": "AC34-" + run_id}
    check("signed test webhook accepts the exact first-month payment", webhook(event)[0] == 201)
    check("payment settles once and unlocks contract signing", sql(f"""
        SELECT COUNT(*) FROM dbo.Invoices i
        JOIN dbo.ResidentProfiles r ON r.Id=i.ResidentProfileId JOIN dbo.Payments p ON p.InvoiceId=i.Id
        WHERE i.Id={invoice_id} AND i.Status=N'Paid' AND p.Status=N'Success' AND r.Status=N'Chờ ký';
    """) == ["1"])

    contract_page = request(admin, "/Admin/ResidenceContract")
    post(admin, "/Admin/ResidenceContract/RecordSignature", {"id": contract_id,
         "__RequestVerificationToken": token(contract_page[1])})
    history = sql(f"""
        SELECT h.Id FROM dbo.ResidenceHistories h JOIN dbo.ResidenceContracts c ON c.Id=h.ResidenceContractId
        JOIN dbo.Giuongs b ON b.MaGiuong=c.MaGiuong
        WHERE c.Id={contract_id} AND c.Status=N'Active' AND b.TrangThai=N'Het' AND h.MovedOutAt IS NULL;
    """)
    check("recording contract signature activates residence and marks bed occupied", len(history) == 1)
    history_id = int(history[0])

    building_id = int(sql(f"SELECT BuildingId FROM dbo.Apartments WHERE Id={room_id};")[0])
    monthly = request(admin, "/Admin/MonthlyInvoice/Index")
    repeated = post(admin, "/Admin/MonthlyInvoice/Issue", {"year": prior_month.year,
                    "month": prior_month.month, "buildingId": building_id,
                    "__RequestVerificationToken": token(monthly[1])})
    check("monthly batch preserves the first prorated invoice instead of issuing a duplicate",
          repeated[0] == 200 and sql(f"""
              SELECT COUNT(*) FROM dbo.Invoices WHERE ResidenceContractId={contract_id}
                  AND BillingPeriod='{prior_month.replace(day=1)}' AND TotalAmount={first_amount} AND Status=N'Paid';
          """) == ["1"] and sql(f"SELECT COUNT(*) FROM dbo.Invoices WHERE ResidenceContractId={contract_id};") == ["1"])

    handover_id = int(sql(f"SELECT Id FROM dbo.RoomHandovers WHERE ResidenceHistoryId={history_id} AND Kind=N'CheckIn';")[0])
    handover_page = request(admin, "/Admin/Handover")
    post(admin, "/Admin/Handover/RecordMeters", {"id": handover_id, "electricity": 1,
         "water": 1, "__RequestVerificationToken": token(handover_page[1])})
    student_handover = request(student, "/User/Handover")
    confirmed = post(student, "/User/Handover/Confirm", {"id": handover_id,
         "condition": "Acceptance check-in", "__RequestVerificationToken": token(student_handover[1])})
    check("student confirmation is attributed to the student",
          confirmed[0] == 200 and "Sinh viên đã xác nhận" in html.unescape(confirmed[1]) and sql(f"""
        SELECT COUNT(*) FROM dbo.RoomHandovers m JOIN dbo.ResidenceHistories h ON m.ResidenceHistoryId=h.Id
        JOIN dbo.ResidenceContracts c ON h.ResidenceContractId=c.Id JOIN dbo.ResidentProfiles r ON c.ResidentProfileId=r.Id
        WHERE m.Id={handover_id} AND m.ConfirmedAt IS NOT NULL AND m.ConfirmedBy=r.UserId;
    """) == ["1"])

    # Recreate the existing expiry worker's stored result to check both renderers.
    sql(f"""
        UPDATE dbo.RoomHandovers SET ConfirmedBy=N'Hệ thống', StudentCondition=N'Mặc định theo biên bản sau 48 giờ.'
        WHERE Id={handover_id};
    """)
    expired_student = request(student, "/User/Handover")
    expired_admin = request(admin, "/Admin/Handover")
    check("system expiry is displayed separately from student confirmation",
          expired_student[0] == 200 and "Hết hạn phản hồi" in html.unescape(expired_student[1]) and
          "Sinh viên đã xác nhận" not in html.unescape(expired_student[1]) and
          expired_admin[0] == 200 and "Hết hạn phản hồi" in html.unescape(expired_admin[1]))



    absence_page = request(student, "/Absence/Index")
    start = dt.datetime.now() + dt.timedelta(hours=2)
    until = start + dt.timedelta(hours=3)
    post(student, "/Absence/Create", {"type": "VeTre", "from": start.isoformat(timespec="minutes"),
         "until": until.isoformat(timespec="minutes"), "reason": "Acceptance absence",
         "__RequestVerificationToken": token(absence_page[1])})
    absence_rows = sql(f"""
        SELECT f.Id FROM dbo.StudentRequestForms f JOIN dbo.ResidenceContracts c ON c.ResidentProfileId=f.ResidentProfileId
        WHERE c.Id={contract_id} AND f.FormType=N'VeTre' AND f.Status=N'ChoDuyet' AND f.AbsenceUntil>f.AbsenceFrom;
    """)
    check("new absence requests are stored in the unified form table", len(absence_rows) == 1)
    absence_id = int(absence_rows[0])
    check("general admin forms do not handle absence approvals",
          request(admin, f"/Admin/FormRequest/Details/{absence_id}")[0] == 404)
    review = request(admin, "/Absence/Review")
    post(admin, "/Absence/Decide", {"id": absence_id, "approve": "true",
         "__RequestVerificationToken": token(review[1])})
    check("absence review stores decision and authorized reviewer", sql(f"""
        SELECT COUNT(*) FROM dbo.StudentRequestForms
        WHERE Id={absence_id} AND Status=N'DaDuyet' AND ReviewedById IS NOT NULL AND ReviewedAt IS NOT NULL;
    """) == ["1"])

    meter_id = int(sql(f"""
        SET XACT_ABORT ON;
        BEGIN TRAN;
        INSERT dbo.UtilityReadings(ApartmentId,Period,ProposedLeaderId,OldElectricity,NewElectricity,
            OldWater,NewWater,ElectricityPhoto,WaterPhoto)
        SELECT ApartmentId,DATEFROMPARTS(YEAR(GETDATE()),MONTH(GETDATE()),1),ResidentProfileId,
            10,12,2,3,0x,0x FROM dbo.ResidenceContracts WHERE Id={contract_id};
        DECLARE @meter int=SCOPE_IDENTITY();
        INSERT dbo.ChiTietHoaDons(MaChiSo,TenKhoanThu,SoLuong,DonGia,ThanhTien,Tier)
        VALUES (@meter,N'Electricity',2,3000,6000,1),(@meter,N'Water',1,5000,5000,1);
        COMMIT;
        SELECT @meter;
    """)[0])
    meter_page = request(admin, "/Admin/Utility")
    post(admin, "/Admin/Utility/Issue", {"id": meter_id, "__RequestVerificationToken": token(meter_page[1])})
    utility_invoice = sql(f"""
        SELECT i.Id FROM dbo.Invoices i JOIN dbo.ChiTietHoaDons d ON d.MaHoaDon=i.Id AND d.MaChiSo=i.UtilityReadingId
        WHERE i.UtilityReadingId={meter_id} AND i.Status=N'Unpaid' AND i.InvoiceKind=N'DienNuoc' AND i.TotalAmount=11000
        GROUP BY i.Id HAVING COUNT(*)=2 AND SUM(d.ThanhTien)=11000;
    """)
    check("issuing utility invoice links the same two pricing rows exactly once",
          len(utility_invoice) == 1 and sql(f"SELECT COUNT(*) FROM dbo.ChiTietHoaDons WHERE MaChiSo={meter_id};") == ["2"])
    utility_invoice_id = int(utility_invoice[0])
    utility_view = request(student, "/User/Utility")
    check("resident can view current utility readings for their room", utility_view[0] == 200 and username in utility_view[1])
    utility_page = request(student, f"/User/Invoice/Details/{utility_invoice_id}")
    utility_payment = post(student, "/User/BankPayment/Create", {"invoiceId": utility_invoice_id,
                           "__RequestVerificationToken": token(utility_page[1])})
    utility_code = re.search(r"KTXT[A-F0-9]{16}", utility_payment[1])
    check("student can open SePay test checkout for shared utilities", utility_payment[0] == 200 and utility_code is not None)
    check("exact shared utility test payment settles",
          webhook(dict(event, id=time.time_ns() // 1000, transferAmount=11000, content=utility_code.group()))[0] == 201
          and sql(f"SELECT Status FROM dbo.Invoices WHERE Id={utility_invoice_id};") == ["Paid"])

    checkout_page = request(student, "/User/Request/Checkout")
    post(student, "/User/Request/Checkout", {"expectedCheckoutDate": dt.date.today().isoformat(),
         "reason": "Acceptance checkout", "roomCondition": "Good",
         "__RequestVerificationToken": token(checkout_page[1])})
    forms = sql(f"""
        SELECT f.Id FROM dbo.StudentRequestForms f JOIN dbo.ResidenceContracts c ON c.ResidentProfileId=f.ResidentProfileId
        WHERE c.Id={contract_id} AND f.FormType=N'Trả phòng' AND f.Status=N'Chờ duyệt';
    """)
    check("student submits checkout after paying outstanding charges", len(forms) == 1)
    form_id = int(forms[0])
    form_page = request(admin, f"/Admin/FormRequest/Details/{form_id}")
    approve = {"id": form_id, "adminNote": "Acceptance settlement",
               "__RequestVerificationToken": token(form_page[1])}
    post(admin, "/Admin/FormRequest/Approve", approve)
    check("checkout approval without a handover does not close contract",
          sql(f"SELECT Status FROM dbo.ResidenceContracts WHERE Id={contract_id};") == ["Active"])

    handover = request(admin, "/Admin/Handover")
    post(admin, "/Admin/Handover/RecordCheckout", {"historyId": history_id, "electricity": 12,
         "water": 3, "compensation": 0, "condition": "Acceptance handover",
         "__RequestVerificationToken": token(handover[1])})
    post(admin, "/Admin/FormRequest/Approve", approve)
    final_rows = sql(f"""
        SELECT i.Id FROM dbo.Invoices i JOIN dbo.ChiTietHoaDons d ON d.MaHoaDon=i.Id
        WHERE i.ResidenceContractId={contract_id} AND i.InvoiceKind=N'TienPhong'
          AND i.BillingPeriod=DATEFROMPARTS(YEAR(GETDATE()),MONTH(GETDATE()),1)
          AND i.TotalAmount={final_amount} AND d.ThanhTien=i.TotalAmount AND i.Status=N'Unpaid';
    """)
    check("checkout before contract end issues the final rent by actual handover days and leaves the contract active",
          len(final_rows) == 1 and sql(f"SELECT Status FROM dbo.ResidenceContracts WHERE Id={contract_id};") == ["Active"])
    post(admin, "/Admin/FormRequest/Approve", approve)
    check("retrying approval does not duplicate the unpaid final invoice", sql(f"""
        SELECT COUNT(*) FROM dbo.Invoices WHERE ResidenceContractId={contract_id} AND InvoiceKind=N'TienPhong';
    """) == ["2"])
    final_id = int(final_rows[0])
    final_page = request(student, f"/User/Invoice/Details/{final_id}")
    final_session = post(student, "/User/BankPayment/Create", {"invoiceId": final_id,
                         "__RequestVerificationToken": token(final_page[1])})
    final_code = re.search(r"KTXT[A-F0-9]{16}", final_session[1])
    check("final prorated rent is payable through SePay test", final_session[0] == 200 and final_code is not None)
    check("exact final rent test payment settles",
          webhook(dict(event, id=time.time_ns() // 1000, transferAmount=final_amount, content=final_code.group()))[0] == 201
          and sql(f"SELECT Status FROM dbo.Invoices WHERE Id={final_id};") == ["Paid"])
    # Simulate a previously settled whole-month invoice and verify that checkout does not
    # rewrite the invoice or post a refund when the current prorated amount is lower.
    old_amount = final_amount + 1000
    sql(f"""
        SET XACT_ABORT ON;
        BEGIN TRAN;
        UPDATE dbo.Invoices SET TotalAmount={old_amount} WHERE Id={final_id};
        UPDATE dbo.ChiTietHoaDons SET DonGia={old_amount}, ThanhTien={old_amount} WHERE MaHoaDon={final_id};
        UPDATE dbo.Payments SET Amount={old_amount} WHERE InvoiceId={final_id} AND Status=N'Success';
        COMMIT;
    """)
    blocked = post(admin, "/Admin/FormRequest/Approve", approve)
    check("an already settled different rent amount requires an explicit review before closing",
          "Có hóa đơn đã phát hành cần đối soát" in html.unescape(blocked[1]) and
          sql(f"SELECT Status FROM dbo.ResidenceContracts WHERE Id={contract_id};") == ["Active"])
    post(admin, "/Admin/FormRequest/Approve", dict(approve, rentReviewed="true", adminNote="Review recorded for acceptance"))
    check("approved rent review keeps the previous settlement and produces no duplicate invoice", sql(f"""
        SELECT COUNT(*) FROM dbo.Invoices i JOIN dbo.Payments p ON p.InvoiceId=i.Id
        WHERE i.Id={final_id} AND i.TotalAmount={old_amount} AND p.Amount={old_amount} AND p.Status=N'Success';
    """) == ["1"] and sql(f"""
        SELECT COUNT(*) FROM dbo.Invoices WHERE ResidenceContractId={contract_id} AND InvoiceKind=N'TienPhong';
    """) == ["2"])
    check("handover and approval close contract, release bed and update occupancy", sql(f"""
        SELECT COUNT(*) FROM dbo.ResidenceContracts c JOIN dbo.ResidentProfiles r ON r.Id=c.ResidentProfileId
        JOIN dbo.Apartments a ON a.Id=c.ApartmentId JOIN dbo.Giuongs b ON b.MaGiuong=c.MaGiuong
        JOIN dbo.ResidenceHistories h ON h.ResidenceContractId=c.Id
        JOIN dbo.RoomHandovers m ON m.ResidenceHistoryId=h.Id
        JOIN dbo.StudentRequestForms f ON f.ResidentProfileId=r.Id
        WHERE c.Id={contract_id} AND c.Status=N'Closed' AND r.ApartmentId IS NULL
          AND a.CurrentOccupancy=0 AND b.TrangThai=N'Trong' AND h.MovedOutAt IS NOT NULL
          AND m.Kind=N'CheckOut' AND m.ConfirmedAt IS NOT NULL AND f.Id={form_id} AND f.Status=N'Đã xử lý';
    """) == ["1"])



    legacy_room, first_bed, second_bed = map(int, sql(f"""
        SET XACT_ABORT ON;
        BEGIN TRAN;
        INSERT dbo.Apartments(BuildingId,ApartmentCode,ApartmentType,MaxOccupancy,CurrentOccupancy,RoomPrice,Status)
        SELECT BuildingId,N'legacy-{run_id}',N'2',2,1,25000,N'Còn chỗ' FROM dbo.Apartments WHERE Id={room_id};
        DECLARE @room int=SCOPE_IDENTITY();
        INSERT dbo.Giuongs(MaPhong,SoGiuong,TrangThai,DaXacNhanTrong) VALUES (@room,N'1',N'Trong',0);
        DECLARE @first int=SCOPE_IDENTITY();
        INSERT dbo.Giuongs(MaPhong,SoGiuong,TrangThai,DaXacNhanTrong) VALUES (@room,N'2',N'Trong',0);
        DECLARE @second int=SCOPE_IDENTITY();
        INSERT dbo.ResidentProfiles(FullName,Status,ApartmentId,CreatedAt)
        VALUES (N'Acceptance legacy occupant',N'Đang ở',@room,SYSDATETIME());
        COMMIT;
        SELECT @room,@first,@second;
    """)[0].split("|"))
    legacy_page = request(admin, f"/Admin/Bed/Index?roomId={legacy_room}")
    check("legacy room retains one place and shows unverified bed positions",
          legacy_page[0] == 200 and "chỗ chờ xác nhận" in legacy_page[1] and "Chưa xác nhận vị trí" in html.unescape(legacy_page[1]))
    check("unverified legacy room is withheld from online registration",
          f"legacy-{run_id}" not in request(client(), "/Auth/Register")[1])
    csrf = token(legacy_page[1])
    result = post(admin, "/Admin/Bed/ConfirmVacant", {"id": first_bed, "__RequestVerificationToken": csrf})
    check("admin can verify one genuinely vacant bed without assigning the legacy occupant",
          result[0] == 200 and sql(f"SELECT COUNT(*) FROM dbo.Giuongs WHERE MaPhong={legacy_room} AND DaXacNhanTrong=1;") == ["1"]
          and sql(f"SELECT COUNT(*) FROM dbo.ResidenceContracts WHERE ApartmentId={legacy_room};") == ["0"])
    check("verified room reopens for registration with one available place",
          f"legacy-{run_id}" in request(client(), "/Auth/Register")[1])
    check("cannot mark the remaining legacy-held bed as vacant",
          post(admin, "/Admin/Bed/ConfirmVacant", {"id": second_bed, "__RequestVerificationToken": csrf})[0] == 409)
    legacy_resident = int(sql(f"SELECT Id FROM dbo.ResidentProfiles WHERE ApartmentId={legacy_room};")[0])
    contract_page = request(admin, "/Admin/ResidenceContract")
    now = dt.datetime.now()
    post(admin, "/Admin/ResidenceContract/RecordExisting", {
        "residentId": legacy_resident, "number": "AC34-LEGACY-" + run_id,
        "start": (now.date() - dt.timedelta(days=20)).isoformat(),
        "end": (now.date() + dt.timedelta(days=40)).isoformat(),
        "signedAt": (now - dt.timedelta(days=20)).isoformat(timespec="minutes"),
        "movedInAt": (now - dt.timedelta(days=19)).isoformat(timespec="minutes"),
        "monthlyPrice": "25000", "deposit": "0", "maGiuong": second_bed,
        "__RequestVerificationToken": token(contract_page[1]),
    })
    check("admin can record the real legacy bed and contract without changing occupancy",
          sql(f"""
              SELECT COUNT(*) FROM dbo.ResidenceContracts c
              JOIN dbo.Giuongs b ON b.MaGiuong=c.MaGiuong JOIN dbo.Apartments a ON a.Id=c.ApartmentId
              WHERE c.ResidentProfileId={legacy_resident} AND c.MaGiuong={second_bed} AND c.Status=N'Active'
              AND b.TrangThai=N'Het' AND a.CurrentOccupancy=1;
          """) == ["1"])
    sql(f"""
        INSERT dbo.ResidentProfiles(FullName,Status,ApartmentId,CreatedAt)
        VALUES (N'Acceptance overflow A',N'Đang ở',{legacy_room},SYSDATETIME()),
               (N'Acceptance overflow B',N'Đang ở',{legacy_room},SYSDATETIME());
        UPDATE dbo.Apartments SET CurrentOccupancy=3, Status=N'Đã đầy' WHERE Id={legacy_room};
    """)
    review = request(admin, f"/Admin/Bed/Index?roomId={legacy_room}&overCapacity=true")
    check("oversubscribed room goes to review and cannot receive new admissions",
          review[0] == 200 and f"legacy-{run_id}" in review[1] and "Vượt sức chứa" in review[1] and
          f"legacy-{run_id}" not in request(client(), "/Auth/Register")[1])
