# nro2-online

Mã nguồn máy chủ game Ngọc Rồng Online (Java/NetBeans) cùng tài nguyên trong `data/`.

## Cấu trúc

- `src/`: mã nguồn máy chủ.
- `data/`: tài nguyên game.
- `lib/`: thư viện Java cần để biên dịch và chạy.
- `nbproject/`, `build.xml`: cấu hình dự án NetBeans/Ant.
- `run.bat`, `compile-src.ps1`: biên dịch mã nguồn và chạy máy chủ trên Windows.

## Chạy trên Windows

1. Cài JDK và MariaDB/MySQL, tạo cơ sở dữ liệu `game` phù hợp với máy chủ.
2. Sao chép `Config.properties.example` thành `Config.properties` và điền cấu hình cục bộ.
3. Chạy `run.bat` để biên dịch và khởi động máy chủ.

`Config.properties` chứa thông tin truy cập cơ sở dữ liệu và không được đưa lên Git.
