#!/bin/bash
# 1) Database chưa có (hoặc RESET_DB=1): chạy nha-xe.sql (script này DROP DATABASE nên chỉ chạy khi cần).
# 2) Luôn chạy mọi migration trong database/migrations theo thứ tự tên (V002, V003, V004...).
#    Mỗi migration viết để chạy lại nhiều lần vẫn an toàn, nên không cần bảng ghi phiên bản.
set -e
SQLCMD() { /opt/mssql-tools18/bin/sqlcmd -S sqlserver -U sa -P "$MSSQL_SA_PASSWORD" -C -I -b "$@"; }
co_db() { SQLCMD -h -1 -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID('NhaXeThongMinh') IS NOT NULL THEN 1 ELSE 0 END" 2>/dev/null | tr -d '[:space:]' | grep -qx 1; }

if [ "$RESET_DB" = "1" ] || ! co_db; then
  echo "Tạo database mới từ nha-xe.sql (không có tài khoản; admin đầu tiên do API tạo từ ADMIN_* trong .env)..."
  SQLCMD -i /scripts/nha-xe.sql > /tmp/init.log
else
  echo "Database NhaXeThongMinh đã có, giữ nguyên dữ liệu."
fi

# SQL Server "healthy" (trả lời SELECT 1 trên master) chưa chắc database ứng dụng
# đã mở xong sau khi khởi động/recovery. Không chỉ đọc DATABASEPROPERTYEX từ master:
# phải kết nối THỰC SỰ vào NhaXeThongMinh thành công rồi mới chạy migration.
db_ready() { SQLCMD -d NhaXeThongMinh -h -1 -Q "SET NOCOUNT ON; SELECT 1" >/dev/null 2>&1; }
ready=0
for i in $(seq 1 60); do
  if db_ready; then ready=1; break; fi
  [ "$i" = 1 ] && echo "Đợi kết nối được database NhaXeThongMinh (tối đa 120 giây)..."
  sleep 2
done
if [ "$ready" != "1" ]; then
  echo "LỖI: SQL Server đã healthy nhưng chưa kết nối được NhaXeThongMinh sau 120 giây. Không chạy migration để tránh lỗi khi DB đang startup/recovery."
  SQLCMD -Q "SET NOCOUNT ON; SELECT name, state_desc, user_access_desc, is_auto_close_on FROM sys.databases WHERE name = N'NhaXeThongMinh';" || true
  exit 1
fi

for f in $(ls /scripts/migrations/V*.sql | sort); do
  echo "Chạy migration $(basename "$f")"
  # Kết quả sqlcmd (gồm cả lỗi Msg ...) ghi tạm; migration lỗi thì in ra log để biết câu nào hỏng
  if ! SQLCMD -i "$f" > /tmp/migration.log 2>&1; then
    echo "LỖI khi chạy $(basename "$f"):"
    cat /tmp/migration.log
    exit 1
  fi
done
echo "Xong."
