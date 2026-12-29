\# Báo cáo tiến độ



\*\*Đề tài:\*\* Website quản lý trung tâm bóng rổ



\*\*Ngày cập nhật:\*\* 29/12/2026



\## Đã hoàn thành



\- FR-01 đến FR-10: đăng nhập theo vai trò, học viên và phụ huynh, lớp và sĩ số, lịch không trùng, điểm danh, học phí và công nợ, đăng ký học thử, cổng phụ huynh, báo cáo, nhắc lịch qua email.

\- NFR-01, NFR-02, NFR-03, NFR-05, NFR-06: băm mật khẩu, bảo vệ dữ liệu học viên, dùng dữ liệu giả, giới hạn form học thử theo IP, giao diện 375px.

\- Kiểm thử tự động xUnit: 48/48 ca đạt (29/12/2026).

\- Bằng chứng lưu trong `evidence/`, bảng truy vết tại `docs/truy\_vet.csv`.



\## Chưa hoàn thành



\- NFR-04 (chạy bằng Docker Compose một lệnh): đã có `Dockerfile` và `docker-compose.yml` nhưng chưa chạy kiểm chứng được, do máy 3,8 GB RAM không đủ cho SQL Server container.



\## Việc tiếp theo



\- Chạy thử Docker Compose trên máy có đủ tài nguyên.

\- Quay video demo và hoàn thiện báo cáo thực tập tốt nghiệp.

