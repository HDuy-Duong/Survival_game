# Monterey: Vịnh Chết (bản demo v5)

Demo sinh tồn zombie 3D, Unity 6 / Built-in Render Pipeline. Thế giới, nhà cửa và UI được dựng bằng code C#. Từ v4 trở đi game dùng thêm model và hoạt ảnh từ các gói asset bên ngoài.

## Asset bên ngoài (không có trong repo)
Repo này công khai, nên các gói asset của bên thứ ba **không** được đưa lên vì giấy phép không cho phân phối lại file gốc. Thiếu các gói này thì game vẫn chạy bằng model dựng sẵn bằng code (fallback). Muốn có đủ hình ảnh thì cần tự import các gói sau rồi chép vào `Assets/Resources` như dưới đây:
- `Assets/Floreswa` (nhân vật nam male01_1..03_3 + kính), `Assets/3D Characters Zombie City Streets Lowpoly Pack - Lite` (zombie SuitMan): prefab chép vào `Assets/Resources/Characters`. Bật **Read/Write** cho các file .fbx nhân vật.
- Hoạt ảnh Mixamo cho người chơi và zombie: `Assets/Resources/Anims/Player`, `Assets/Resources/Anims/Zombie`.
- Vũ khí: ithappy Weapons_FREE, Low Poly Weapon Series, LowPoly Free Tools; cây LPEnviroment; nhà Imersa Small Town Buildings, BurgerPiz: chép vào `Assets/Resources/Models` (Weapons, Trees, Imersa, BurgerPiz). Tên file cần khớp với bảng trong `Assets/Scripts/World/AssetLib.cs`.

## Công cụ debug
Menu **Monterey > Debug** chụp ảnh dáng đi/chạy, các góc nhìn nhân vật và toàn bộ vũ khí (lưu vào thư mục `DebugShots/` cạnh project). Cần đang chạy Play.

## Chạy
1. Mở thư mục này bằng Unity Hub.
2. Menu **Monterey > Play Demo (chạy thử)** hoặc **Monterey > Play Test Map** (map thử nhỏ) (hoặc mở scene bất kỳ và nhấn Play — game tự khởi tạo).
3. Tắt bộ gõ tiếng Việt khi chơi (nó chặn phím W). Phím mũi tên cũng dùng được.

## Điều khiển
WASD/mũi tên di chuyển · Shift chạy · Space nhảy · Chuột trái đánh/bắn · Chuột phải ngắm · **V xô ngã zombie** · R nạp đạn · Q đổi vũ khí · F đèn · E tương tác · G lấy nước vào đồ chứa · Tab/I túi đồ · M bản đồ · Esc menu

## Có gì trong v2
- Bản đồ 1.5 km x 1.5 km, hướng theo thực tế (Bắc ở trên): Monterey, Pacific Grove, Carmel, Seaside, Sand City, Marina, cảng Cannery Row, hải đăng Point Pinos, Fort Ord, thung lũng Salinas (nông trại), rừng Del Monte, hồ El Estero / Laguna Grande / Laguna Seca. Mật độ công trình xen kẽ tự nhiên như ngoài đời.
- Khí hậu ven biển bình thường: trời xanh, sương mù buổi sáng, mưa rào; cây thông, bách Monterey, sồi, hoa poppy, ruộng ngô.
- Công trình vào được, có nội thất và nhiều tầng (cầu thang): House 1-4, Apartment 1-4, Hotel, Hospital, School, Restaurant, Bank, Convenience store, Gas station, Office, Carpark, nhà kho, nhà máy, thư viện, cabin, doanh trại, kho vũ khí... Đèn giao thông (2 mẫu), đèn đường.
- Storage: tủ quần áo, tủ ngăn kéo, tủ lạnh, thùng gỗ, hộp đạn, thùng các-tông, hộp đồ nghề, bao tải, các loại ba lô/túi, rương; xác người / zombie / động vật / người chơi.
- Nấu ăn: bếp ga, lò nướng, lò vi sóng, lửa trại. Đồ chứa nước: chai, cốc, ly, bi đông, túi da, nồi, ấm; nguồn nước: hồ (bẩn), giếng, bồn nước, vòi, tấm nhựa hứng mưa.
- Zombie: đứng yên, lang thang, nghe tiếng động, nhìn (bị tường che), đuổi (chạy/đi), vung tay tấn công, bị xô ngã, bốc cháy (lây sang con khác), đàn zombie (Horde), mang theo vật phẩm.
- Động vật: hươu, thỏ, sóc, gấu mèo, lợn rừng, rắn, thằn lằn, quạ, bồ câu, mòng biển, cá sấu (Laguna Seca), chó (đi theo và cắn zombie), gà, bò, cừu.

Nội thất công trình chỉ được tạo khi người chơi đến gần (~60 m) để giữ hiệu năng.
