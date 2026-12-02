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

## Windows Launcher (`Nro2Launcher.exe`)

- `launcher/`: mã nguồn (`Program.cs`), icon và script biên dịch `build-launcher.ps1` (build ra `out/Nro2Launcher.exe`).
- `launcher-version.json`: manifest phiên bản client mới nhất cho Launcher kiểm tra qua GitHub. Khi phát hành bản Windows mới (`Nro2-online-Windows.zip`), chỉ cần cập nhật `version`, `download_url`, `sha256` (và `dll_sha256`) trong `launcher-version.json` rồi push lên `main` là toàn bộ Launcher của người chơi sẽ tự tải bản mới.
