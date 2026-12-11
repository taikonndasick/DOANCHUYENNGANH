# Đối chiếu nội quy mẫu với source

Đối chiếu ngày 02/12/2026 cho bản nội quy 1.0. Tài liệu này phục vụ triển khai và rà soát; không đưa các đường dẫn source bên dưới vào câu trả lời dành cho sinh viên.

## Các quyết định đã chốt trong trao đổi

- Cổng mở 05:00–23:00, yên tĩnh 22:00–06:00. Biết trước sẽ về muộn thì đăng ký trước; sau 23:00 phải báo bảo vệ; khẩn cấp được giải trình sau.
- Giữ điều kiện chuyển phòng còn ít nhất 30 ngày, cơ chế biên bản 48 giờ và cảnh báo quá hạn từ 7 ngày theo source.
- Giá và cọc theo hợp đồng/hóa đơn; bồi thường theo biên bản; chưa đặt mức phạt tiền cố định. Bảng điểm lấy theo source để rà soát.
- Không nấu ăn, dùng thiết bị đun nấu hoặc tự sửa điện trong phòng; chỉ nấu ở khu vực được bố trí.
- Khách đăng ký tại bảo vệ, xuất trình giấy tờ để đối chiếu, đến trong 08:00–21:00, chỉ tiếp tại khu vực quy định, không ở qua đêm. Chưa xây chức năng đăng ký khách.
- Tháng ở không đủ ngày phải đối soát trước khi thu; chưa chốt công thức và chưa sửa cách tính tự động.

## Bảng đối chiếu

Các đường dẫn dưới đây tính từ thư mục `doancoso`.

| Điều | Căn cứ hoặc vị trí source | Phạm vi đã có và phần cần lưu ý |
| --- | --- | --- |
| 2–3 | `Controllers/DormAssistantController.cs`, `Areas/Reception/Controllers/RepairController.cs` | Trợ lý lọc theo vai trò, công việc lọc theo tài khoản nhân viên. Chưa tuyên bố toàn bộ controller khác đã đạt cùng mức giới hạn. |
| 4 | `Controllers/AuthController.cs`, `Areas/Admin/Controllers/RegistrationRequestController.cs` | Có kiểm tra đợt mở, giới tính, giường trống và xét duyệt. |
| 5 | `Services/RoomHoldExpiryWorker.cs` | Hết hạn chỉ xét hóa đơn giữ chỗ chưa thanh toán có liên kết yêu cầu đăng ký; không mở rộng thành hủy mọi hợp đồng vì hóa đơn quá hạn. Luồng hiện tạo hạn khoản ban đầu 5 ngày. |
| 6, 20 | `Models/ResidenceContract.cs`, `Services/MonthlyBilling.cs` | Lưu giá tháng/cọc trên hợp đồng, thu từng tháng. Hàm phát hành tiền phòng tháng hiện đặt hạn thanh toán sau 15 ngày kể từ phát hành; nội quy dùng hạn trên hóa đơn để không áp chung 15 ngày cho mọi khoản. |
| 7 | `Services/BedAllocation.cs`, `Models/Giuong.cs` | Quản lý từng giường theo phương án báo cáo tuần 6. |
| 8 | `Areas/User/Controllers/HandoverController.cs`, `Services/RoomHoldExpiryWorker.cs` | Mốc 48 giờ theo ReadyAt; phản hồi sai lệch khi chưa xác nhận sẽ đặt ReadyAt về rỗng. Tự xác nhận do worker định kỳ thực hiện, không cam kết đúng từng giây. |
| 9 | `Areas/User/Controllers/ProfileController.cs` — Transfer | Kiểm tra hợp đồng còn 30 ngày, hóa đơn cá nhân Unpaid, đơn chờ, cùng loại/cùng giá, giường đích và giới tính; lý do ít nhất 10 ký tự. Không mô tả nhầm thành chỉ chặn nợ quá hạn hoặc cả hóa đơn chung của phòng. |
| 10 | `Areas/User/Controllers/ProfileController.cs` — Renew | Đợt mở, hợp đồng còn hạn, kỳ nối tiếp và không có hóa đơn cá nhân Unpaid quá hạn. Điều kiện này khác điều kiện chuyển phòng. |
| 11, 18 | `Areas/User/Controllers/RequestController.cs`, `Areas/Admin/Controllers/HandoverController.cs` | Có đơn trả phòng, kiểm kê/chỉ số và hóa đơn bồi thường; chưa chốt công thức hoàn cọc hay thời hạn báo trước. Bồi thường được ghi bởi người có quyền; chưa có bước duyệt bồi thường riêng. |
| 12 | Quyết định của chủ đồ án | Chưa có cấu hình hoặc kiểm tra tự động khung giờ 05:00–23:00. Ghi thành quy định mẫu không đồng nghĩa backend đã cưỡng chế. |
| 13 | `Controllers/AbsenceController.cs` | Có ba loại đơn và xét duyệt/hủy; Admin và Technician hiện đều có quyền duyệt. Chưa có vai trò bảo vệ riêng, quy trình khai bổ sung khẩn cấp hoặc xác nhận đã về. Không phát cảnh báo vắng mặt. |
| 14 | Quyết định của chủ đồ án | Thực hiện tại bảo vệ; không có đăng ký khách trên web. Không bổ sung bảng khách hoặc mở rộng model trong lần biên soạn này. |
| 15–17 | Quyết định của chủ đồ án và các nguyên tắc sinh hoạt của bản mẫu | Khung yên tĩnh, không nấu ăn trong phòng đã được chốt; các nguyên tắc vệ sinh/an toàn là nội dung biên soạn cho bản mẫu. Chưa có cảm biến hoặc chức năng tự xác định vi phạm. |
| 19 | `Areas/Admin/Controllers/RepairController.cs`, `Areas/Reception/Controllers/RepairController.cs`, `Services/DormQuestionMatching.cs` | Phân công, cập nhật tiến độ, ghi kết quả; nhãn chuyên môn và ưu tiên trợ lý chỉ là gợi ý. |
| 20 | `Areas/Admin/Controllers/MonthlyInvoiceController.cs` | Bỏ qua tháng không đủ ngày; đối soát hóa đơn trọn kỳ cũ trước khi phát hành mới. Chưa có công thức chia hóa đơn phòng thành nghĩa vụ mỗi người. |
| 21 | `Services/SmartAlerts.cs` | Hóa đơn Unpaid và DueDate ít nhất 7 ngày trước thời điểm kiểm tra thì sinh cảnh báo; không tự tính phạt. |
| 22 | `Areas/Admin/Controllers/DisciplineController.cs` | Điểm 100 cộng tổng ghi nhận theo kỳ; đúng tám mức trong nội quy. Chỉ gửi cảnh cáo khi điểm đi qua ngưỡng từ ít nhất 50 xuống dưới 50. Source chưa chặn cộng vượt 100, chưa có quy tắc tái phạm và vẫn cho nhập tiền phạt thủ công. Chưa tự ghi nhận lỗi từ giờ về. |
| 23 | `Controllers/DisciplineExplanationController.cs`, `Areas/User/Controllers/FormController.cs` | Có giải trình và gửi đơn; chưa chốt thời hạn xử lý cam kết. |
| 24 | `Services/GeminiAssistant.cs`, `Services/AssistantConversation.cs`, `Controllers/AuthController.cs`, `Services/AuditActionFilter.cs` | API chỉ nhận bài được duyệt công khai hoặc nhãn sự cố; tra cứu cá nhân ở nội bộ. Phiên tối đa 6 lượt, idle 30 phút, xóa khi đăng nhập/đăng xuất; nhật ký POST chỉ chứa metadata. |

## Nguồn tham khảo bên ngoài

Trang hướng dẫn KTX ĐHQG-HCM do chủ đồ án cung cấp: <https://huongdan.ktxhcm.edu.vn/>. Danh mục biểu mẫu tại <https://huongdan.ktxhcm.edu.vn/bieu-mau> được dùng để nhận diện các nhóm thủ tục cần tham khảo.

Chưa nhập nguyên văn biểu mẫu hoặc áp dụng mốc giờ, mức thu, mức xử lý từ website này. Truy cập trực tiếp trước đó gặp lỗi; nội dung tìm kiếm lập chỉ mục chỉ giúp xác định chủ đề, không dùng làm căn cứ xác nhận nội quy chi tiết. Giờ cổng, giờ yên tĩnh và giờ tiếp khách của bản mẫu là quyết định của chủ đồ án, không gán cho KTX ĐHQG-HCM.

## Phạm vi của lần biên soạn

Chỉ tạo tài liệu. Không sửa controller, model, phân quyền, seed, migration hoặc database. Chưa nhập nội quy vào bảng tri thức và chưa bật gửi tài liệu này ra Gemini. Khi nhập cho trợ lý, chia theo từng điều, giữ số điều và phiên bản để truy xuất nguồn; chỉ nhập bản đã được rà soát, tránh đưa tài liệu đối chiếu kỹ thuật này vào kho trả lời sinh viên.

## Kiểm tra trước khi triển khai tiếp

1. Rà soát tám mức điểm, nhất là trường hợp về muộn đã được duyệt, để không áp dụng máy móc.
2. Đối chiếu quyền nhân viên ở bàn giao và duyệt ra/vào với phạm vi công việc mong muốn; source hiện cho Technician các quyền này, chưa có tài khoản bảo vệ riêng.
3. Kiểm tra câu hỏi giờ đóng cửa phải trỏ Điều 12–13, câu hỏi nấu ăn trỏ Điều 16 và cảnh báo quá hạn trỏ Điều 21.
4. Với phần chưa chốt ở Phụ lục B, trợ lý phải báo chưa có quy định cụ thể, không suy diễn mức thu hoặc hình thức xử lý.
5. Chỉ sau khi có yêu cầu triển khai tiếp mới cập nhật kho tri thức và các quy tắc backend cần thay đổi.
