# Thiết lập Gemini cho bản kiểm thử

## Tạo khóa và kiểm tra tài khoản

Mở [trang API Keys của Google AI Studio](https://aistudio.google.com/apikey), đăng nhập Google và tạo khóa cho project dùng thử. Kiểm tra project đang dùng Free tier; không chọn nâng cấp thanh toán nếu mục tiêu là dùng miễn phí. API key gắn với Google Cloud project; tài khoản dùng ứng dụng Gemini không tự xác nhận trạng thái quota hoặc thanh toán của project API.

Model dự kiến là `gemini-3.1-flash-lite`. [Bảng giá chính thức](https://ai.google.dev/gemini-api/docs/pricing#gemini-3.1-flash-lite) kiểm tra ngày 02/12/2026 có Free tier cho đầu vào/đầu ra. Khả năng sử dụng và quota thực tế phụ thuộc project. Không tự đổi sang model khác khi lỗi.

## Chọn nội dung thử

Đăng nhập admin ở bản test, mở `/DormAssistant/Knowledge`. Bắt đầu bằng một điều nội quy, ví dụ `NQ-16` về nấu ăn và thiết bị điện. Kiểm tra toàn bộ bài, đặt Đã duyệt và chỉ đánh dấu công khai nếu bài không có dữ liệu cá nhân, bí mật hoặc nội dung không được phép gửi ra ngoài. Lưu bài và ghi số ID hiện ở đầu tiêu đề, ví dụ `#17` nghĩa là ID 17; không suy ra ID từ số điều.

Không đưa hồ sơ sinh viên hoặc số liệu tài chính vào nội dung công khai. Theo [điều khoản Gemini API miễn phí](https://ai.google.dev/gemini-api/terms#unpaid-services), nội dung gửi lên có thể được dùng để cải thiện sản phẩm và không được chứa thông tin cá nhân, nhạy cảm hoặc bí mật.

## Chạy bản thử

Dừng phiên web đang chạy trên cổng 5295. Mở PowerShell tại `E:\doanchuyennganh\doancoso` và chạy:

```powershell
.\Run-GeminiTest.ps1 -PublicKnowledgeIds 17
```

Thay 17 bằng ID bài vừa kiểm tra. Có thể chọn nhiều bài bằng danh sách `17,18`, nhưng nên thử một bài trước. Script yêu cầu xác nhận đã kiểm tra Free tier, sau đó nhập API key ở ô nhập ẩn. Không gửi API key vào chat, không ghi vào source hoặc ảnh chụp màn hình.

Khóa chỉ được truyền qua biến môi trường của phiên chạy và được gỡ/khôi phục khi phiên kết thúc; script không ghi khóa ra file. Ứng dụng cần giữ khóa trong bộ nhớ để gửi yêu cầu API, nên đây không phải cơ chế mã hóa khóa trong lúc chạy. Các giới hạn 3 lượt/phút và 30 lượt/ngày là giới hạn trong ứng dụng, đặt lại khi tiến trình khởi động lại; chúng không kiểm tra billing và không bảo đảm miễn phí cho project đang bật trả phí.

Script dùng `Run-Test.ps1`, chỉ mở database kiểm thử. Không chạy migration và không thay database gốc. Muốn kiểm tra script mà chưa có key:

```powershell
.\Run-GeminiTest.ps1 -CheckOnly
```

## Câu hỏi kiểm tra

Đăng nhập sinh viên, mở `/DormAssistant/Index`, xóa ngữ cảnh và hỏi “Có được nấu ăn trong phòng không?”. Nếu nhánh API trả nội dung hợp lệ, câu trả lời hiện nhãn Gemini và nguồn Điều 16. Nếu vẫn trả nội bộ, kiểm tra ID, trạng thái duyệt, đánh dấu công khai, quyền model và quota; chưa được xem việc có cấu hình là đã kết nối API thành công.

Câu hỏi cá nhân và hướng dẫn biểu mẫu có thể trả lời hoàn toàn nội bộ theo thiết kế. Không dùng câu “Phòng của tôi” hoặc “Cách trả phòng” làm bằng chứng Gemini đã trả lời. Không có khóa thật và phản hồi thật thì chưa thể xác nhận kết nối trực tiếp đã thành công.
