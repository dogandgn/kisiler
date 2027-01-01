# KİŞİLER 1.8 · Expedition Help

Expedition Help, normal haritalarda veya Grand Expedition’da oynayan ve fiyatlara bakarken oyundan ayrılmak istemeyen Windows oyuncuları için hazırlandı. Amaç, görünen ödüllerle birlikte hareket ve savaş süresini hesaba katan tek bir yerleştirme sırası göstermek. Tablet girişi veya farm profili seçimi gerekmez. [Dört adımda kullanım](../README.tr.md#expedition-help--dört-adım)

## Sabit harita penceresi

[Grand Expedition’da simgeler, F7 ile alan etkisi ve rota öncelikleri](GrandExpedition.md)

**F7 ile fiyat bakmak için harita onayı gerekmez.** Oyunda Remnant kitabını açıp F7’ye bas. Fiyatlar kitabın sağında görünür. Onaylı haritada güvenle eşleşen taş aynı anda kaydedilir. Önizlemede fiyatlara bakmak herhangi bir taşı kaydetmez. Sabitlenmiş pencere kitabı veya fiyatları örtecekse geçici olarak gizlenir. F8 fiyatları kapatır ve gizlenen pencereyi geri getirir.

F9 taraması üst üste gelen taş ve ödüllerin açıkta kalan bölümlerini karşılaştırır. Planlayıcıda sıkışan ödüller kısa çizgilerle konumlarına bağlanır. Her birinin üstüne gelerek türünü görebilirsin. Yakınlaştırma veya işaretlerin ayrılması rota hesabındaki konumları değiştirmez. Tamamen örtülü simgeler tek görüntüden doğrulanamaz.

Planlayıcı, onaylanan TAB karesinde görünen işaretlerin koordinatlarını, harita kırpımını ve sınır çizgilerini aynı ölçekte saklar. Oyuncu hareketi pencereyi kaydırmaz. Yakınlaştırma ve kaydırma yalnızca görünümü değiştirir. Çizgiler görsel referanstır. Gizli alanları, engelleri veya oyundaki yerleştirme iznini doğrulamaz.

Her lig için son onaylı harita, varsa ikinci onaylı bölge, kitap satırları ve küçük görüntüleri, yerleştirme izi, rota tercihleri ve düzenlenen noktalar yerelde tutulur. Expedition Help her açılışta kapalıdır. Planlayıcı modunda yardımcıyı açtığında kayıtlı harita geri yüklenir ve ödüller eldeki fiyatlarla değerlendirilir. Onaylanmamış bir tarama mevcut kaydın yerine geçmez. **Yeni harita** bu ligdeki kaydı temizler. Oyunun kendi ödül seçimi ve yerleştirme işlemleri kullanıcıya aittir.

Pencere testinin girdileri sırasıyla 14 taşlı Stagnant Basin dosya listesi, iki alanlı Rockpools karesi, etiketsiz Lush Isle karesi, çıktı klasörü, dokuz taşlı Stagnant Basin dosya listesi ve sayaç üstünde ipucu olan 12. adım karesidir.

```text
dotnet run --project tests/RepaintChecks.csproj -c Debug -- --desk <liste14> <rockpools> <lush> <çıktı> <liste9> <adım12>
```

F7 ve çakışma kontrolünde ilk girdi 15 patlayıcılı Stagnant Basin TAB görüntüsüdür. R13’ün iki yanında birer Currency bulunur. İkinci girdi, yukarıdaki 18 patlayıcılı Stagnant Basin listesidir. Test, örneklerden aldığı on sabit simgeyi ikili olarak her iki sırada üst üste getirir. Ayrıca F7 fiyatlarını harita onayından önce ve sonra kontrol eder.

```text
dotnet run --project tests/RepaintChecks.csproj -c Debug -- --cluster <stagnant15> <liste14> <çıktı>
```

## Planlayıcıdan TAB’a rota çizme

Tüm kitaplar kaydedilip geçerli bir rota hazırlandığında haritanın sağ altında **Haritada göster** düğmesi belirir. Bu düğme kompakt görünümde de vardır. Açtıktan sonra oyuna dönüp TAB’ı göster. Yalnızca seçili rotanın halkaları, numaraları, bağlantıları ve mavi izi çizilir. Kaydedilen kitaplarla karar tablosu planlayıcıda kalır. F7 ile açılan fiyatlar bu düğmeden bağımsız çalışır. Ana ekrandaki **Oyun üstüne geç** tüm yardım akışını değiştirir ve bu işlem için gerekmez.

TAB kapandığında, kitap açıldığında, oyun odağı kaybolduğunda veya işaretler eşleşmediğinde çizim gizlenir. Aynı harita tekrar tanınınca geri gelir. Sayaç bir açıklamanın altında kalırsa konum doğrulanabildiği sürece son onaylı iz ve devamı görünür. Sayaç geri gelene kadar ilerleme değişmez.

**Haritada gizle** yalnızca çizimi kapatır. Yerleştirme doğrulamasını durdurmak için **Takip açık** düğmesine bas. A ve B alanlarında çizim tercihi ayrıdır. Yeni haritada ve uygulama yeniden başladığında çizim kapalı başlar.

## Haritayı ve taşı doğrulama

TAB açıkken Detonator, taşlar ve patlayıcı sayacı görünür durumdayken F9’a bas. Yardımcı iki görüntüyü haritanın kaymasını hesaba katarak karşılaştırır. Taş konumları uyuşmuyorsa bir kare daha alır. Üç kare aynı bölgeye hizalanabiliyorsa en az iki karede görülen taşları tutar. Önizlemede bölgeyi, taş sayısını ve Detonator’ın yerini kontrol et. Shift+F9 ile onayla.

Soluk simgelerde ve sandıkla örtüşen taşlarda simgenin açıkta kalan kısmı da karşılaştırılır. Tamamen kapanmış bir simge varsa TAB haritasını biraz kaydırıp F9 ile yeniden tara. Bir kitabı F7 ile okuttuğunda uygulama taşı seçmeni isterse kitabı kapat, TAB’ı aç, imleci doğru mavi simgeye getir ve yeniden F7’ye bas. Panelde kaydedilen R numarasını kontrol et.

[Fubgun’ın Scorched Cay örneğinde](https://www.youtube.com/watch?v=HwzXFKAIh_g&t=55s) patlayıcı sayısını ve menzili değiştiren özellikler görülüyor. [Exhumed Passage oynanışında](https://www.youtube.com/watch?v=LOCSAtbunho&t=672s) harita işaretlerinin arkasındaki zemin ve üstlerindeki yazılar değişiyor. Bu örnekler test koşullarının seçiminde kullanıldı. Bir güncelleme simgelerin şeklini değiştirirse tanıma yeniden sınanmalı.

Yerel kontrol için `dotnet run --project tests/RepaintChecks.csproj -c Debug -- --visibility <Rockpools> <çift-Rockpools> <Stagnant-14> <Lush-Isle> <kaydırılmış-Lush-Isle> <Stagnant-9>` komutu altı referans TAB karesini bekler. Her karede asıl görüntü, gölge, aydınlık örtü, bulanıklık, kısmi örtüşme, kaydırma ve geniş ekran benzetimi sınanır. F7 hedef kontrolü kitap metninden bağımsızdır.

## Normal haritada bölge seçimi

TAB haritasında F9 ile tara. İki Expedition varsa istediğin bölgenin mavi taşlarından birine veya Detonator’ına gelerek F9’a bas. A veya B seçimini ve o bölgedeki taşları kontrol et. Shift+F9 ile onayla. Sonra her kitabı açıkken F7 ile kaydet. Eksik taş kaldıkça panelde numarası görünür. Son kitaptan sonra rotayı planlayıcıdan incele. Oyunda görmek için Haritada göster’i seçip TAB’ı aç. Bölge değiştirirken diğer gruptaki bir taşın üzerinde F9’a bas ve onayla. Aynı harita eşleşirse önceki bölgenin kayıtlarını ve izini tekrar görebilirsin.

Uygulama her küçük alan için bir Detonator, 2–8 görünür Remnant ve yerleştirilenlerle birlikte en fazla 9 patlayıcı arar. İki görüntüde en az iki yakın taş ve başlangıç konumu eşleşmelidir. İki bölgeyi ayırmak için iki Detonator ve iki sayaç da görünür olsun. Haritadaki A/B sırası sayaçların ekrandaki sırasını belirtmez. Farklı sayaç değerleri eşit başlangıç bütçesi varsayımıyla, iki bölgenin görünen patlayıcı izleriyle karşılaştırılır. Yeni yerleştirme için ayrıca seçilen bölgede kesintisiz bir iz gerekir. Belirsizlikte yeniden tara. Önceden onaylanan Grand haritası sayaç düştüğünde aynı modda kalır.

Rockpools örneğinde 5 haktan 4 nokta önerildi. Sonuncu hak için yeni hedef bulunmadığında uygulama onu yedek gösterir. Rota görünen işaretlere ve tahmini menzile dayanır. Görüntüdeki her dünya bayrağının TAB koordinatı bilinmez.

Yerel Windows testi için `dotnet run --project tests/RepaintChecks.csproj -c Debug -- --regular <Rockpools-görüntüsü> <çıktı>` veya aynı komutta `--sites <temiz-görüntü> <işaretli-görüntü> <çıktı>` kullanılabilir. Gerçek TAB görüntüleriyle taş, sayaç, bölge seçimi ve çizim sonrası yeniden okuma sınanır. Normal harita kitapları, sayaç değişimi, yerleştirme ve geri alma benzetimdir.

## Rün aktarımı ve patlama sırası

[Fubgun’ın Grand Expedition örneğinde](https://www.youtube.com/watch?v=7WqPIdTeYiY&t=847s) güçlü bir aktarım erken alınır. Menzil ve patlayıcı sayısı elverdiğinde zincirin ilerisine 7 veya daha fazla rünlü birkaç tarif bırakılır. [DevilCat’in açıklaması](https://devilcatpoe.com/en/leagues/expedition-0-5-5) ve [Bjotao’nun aktarım örneği](https://www.youtube.com/watch?v=-IcoMZ7ywtQ&t=211s) aynı rünün tekrarı yerine farklı aktarımları önerir. Uygulama bu yaklaşımı normal haritalara da uyarlar. Puan ağırlıkları uygulamanın tahminidir.

Öncelik taçlı yuvadaki Opulent ve Power, ardından Death ve Bond, sonra Time, Oath, Soul ve Rebirth’tür. Bir rün bir kez sayılır. Aynı patlamadaki taşlar birbirine aktarım puanı vermez. Sonraki taşta seçilen tarifin tahmini dalga sayısı kullanılır. [Oyun açıklamasına göre](https://poe2db.tw/Verisium_Remnant) dalga sayısını kullanılan yazıtlar belirler. Taşın boş yuvaları sayılmaz. Panel bir olası aktarımı gösterir. Atlas tercihleri ve gerçek düşen eşya miktarı ekrandan doğrulanamaz. Ödül seçimini ve yeşil patlama alanını oyunda kontrol et.

## 29 Aralık 2026 · Ödül satırını seçme

[Fubgun’ın 1.0 rehberinde 10.50–12.50](https://www.youtube.com/watch?v=dhq32DLp5wM&t=650s) güçlü taçları önce, yedi ve üzeri yazıtlı tarifleri mümkün olduğunca sonraki patlamalarda kullanmayı öneriyor. [Bjotao’nun 03.06–05.11 anlatımı](https://www.youtube.com/watch?v=-IcoMZ7ywtQ&t=186s) farklı aktarımları en uzun tarifte bir araya getirmeyi hedefliyor. Bu bölümlerin YouTube dökümleri incelendi. [Gnejs](https://poe.gnejs.app/poe2/expedition/runes) ve [oyundaki tarif listesi](https://poe2db.tw/us/Runeshape_Combinations) ile taçlı yuva ve tarif uzunluğu karşılaştırıldı. Rünlerin kendi aralarındaki sıralaması rehberlerde değişebiliyor.

Panelde `*` görünen satır bir öneridir. Yıldız yoksa seçilen hedefte bir satır tıklaması görülmüştür. Panelden sonra oyundaki seçimi kontrol et. F7 ile tekrar okuturken aynı kitaptaki seçimin korunur. Liquid Verisium ile kitap değiştiyse doğru R numarasını kontrol edip değişimi onayla.

Uygulama önce mevcut fiyatlara ve dalga sayısına göre bir rota dener. Üzerinde seçim görülmeyen taşlarda yakın fiyatlı alternatiflerin aynı zincire katkısını hesaplar. Daha ucuz bir satıra geçişte kabul edilen fiyat farkı en fazla 0,4 C ve aynı zamanda en fazla ilk satır önerisinin yüzde 10’u artı 0,05 C’dir. Bu sınır uygulamanın tercihidir. Öneri değişirse bir kez daha rota arar. Yeni sıra satır önerisini desteklemezse ilk plana döner. Onaylanan yerleştirmedeki satır geri alınana kadar korunur.

Aktarım puanı ödül fiyatına eklenmez. Dalgası belirsiz tarif için planlama sırasında dört dalgalık süre payı ayrılır. Bu varsayım ekrandaki sayıya girmez. `?` dalga sayısı bilinmediğinde, `+` yalnız bir kısmı hesaplandığında görünür. Atlas ayarları ve arazinin yerleştirmeye izin verip vermediği ekrandan kesin olarak bilinemez.

## Kararları etkileyen örnekler

28 Aralık 2026 tarihinde incelenen kaynaklar

- [POE Index](https://www.poeindex.com/expedition-planner) yuva sayısına göre filtreleme ile çözülen seçimleri ayırıyor. [PoE2DB](https://poe2db.tw/us/Runeshape_Combinations) rün dizilerini ve ödülleri listeliyor. KİŞİLER açık kitaptaki satırları konumla eşleştirir. Bilinmeyen bir tarife fiyat uydurmaz. Ödül ve miktar yalnızca bir tarife karşılık geliyorsa altın yuvanın rününü çıkarır.
- [Gnejs Rumours](https://poe.gnejs.app/poe2/expedition/rumours) öncelikleri sınıflandırıyor. [Gnejs Rune Proliferations](https://poe.gnejs.app/poe2/expedition/runes) sonraki patlamalara aktarılan rünleri ve tekrarlanan etkinin birikmediğini açıklıyor. Seçim sırası için bu etkiler ayrı puan alır. Aynı rün ikinci kez ek puan kazandırmaz. İki ayrı Remnant’ın gerçek tarif ödülleri ayrı ayrı sayılır.
- [Lolcohol](https://mobalytics.gg/poe-2/profile/lolcohol/guides/grand-expeditions-and-logbooks) seçimleri rota öncesi yapmayı anlatıyor. Ödülleri oyuncu seçer. Uygulama gördüğü satır tıklamasını dikkate alır. Oyunun seçimi kaydettiğini doğrulayamaz.
- [1.0.1 yama notları](https://poe2db.tw/us/Version_1.0.1) ve [Hotfix 5’e kadar güncelleme listesi](https://waypost.gg/poe-2/patch-notes) kontrol edildi. Sayaç kaybolursa izleme duraklar. Yerleştirmenin tamamlandığını göstermek için eşleşen harita ve sıfır sayacı aranır.

## Haritayı doğrulama

İki bölge onaylandıktan sonra F9 taramasında bir Detonator kaybolursa ikinci bölgenin kayıtları korunur. İki Detonator ve iki sayacı gösterip yeniden tara. Bir taş A ve B’ye aynı ölçüde yakınsa uygulama hangi bölgeye ait olduğunu tahmin ederek kaydetmez.

Harita ve sayaç testini `--scaled <tek TAB> <çift TAB> <Grand TAB>` ile çalıştırabilirsin. Rockpools ve Stagnant Basin’in 1919×1079 görüntülerinde, bunların 1280×720, 1366×768 ve 1600×900 kopyalarında 4, 4+4 ve 14 taş, Detonator konumları ve başlangıç sayaçları kontrol edildi. Çizilmiş panelin 720p’de haritayı engellemediği de sınandı. Bunlar ölçeklenmiş testlerdir. Küçük çözünürlükte F7 için kitap, oyuncu işareti veya rün çubuğu yeterince net olmayabilir. Eşleşme beklerse TAB’da ilgili taşın simgesinde F7’yi kullan.

Sürümü panelin üstünde görebilirsin. Harita açılırken ilk iki görüntüde kenar, Detonator sayısı veya sayaç uyuşmazsa F9 bir kare daha okuyabilir. Onay için eşleşen iki görüntü ve okunabilen bir sayaç gerekir.

Lush Isle’da Checkpoint yazısı Detonator simgesinin ortasını örtebiliyor. Bu durumda uygulama üstteki T kolunu ve alttaki gövdeyi ayrı ayrı kontrol ediyor. İkisi de eşleşirse simgeyi kabul ediyor. Sandıkla örtüşen mavi taşları F9 taramasında ve onaydan sonraki F7 eşleştirmesinde ayrıca arıyor. Taş sayısı her haritada görüntüden belirleniyor. Detonator tamamen kapanırsa veya kenar uyarısı devam ederse TAB haritasını kaydırıp F9 ile yeniden tara.

Yerel test için `--lush <etiketsiz-TAB> <eski-etiketli-TAB> <çıktı>` kullanılır. Etiketsiz örnekte 14 taşın konumu, 15 patlayıcı, yeni etiketler açıkken tekrar okuma ve 720p, 768p, 900p kopyaları kontrol edilir. Geçici kenar uyarısı ve bekleyen iki F7 kitap kaydı testte canlandırılır.

`--trigger <etiketsiz-TAB> <kaydırılmış-TAB> <çıktı>` ile aynı haritanın açık renkli zemin üzerindeki görünümünü dene. Test iki konumdaki taş numaralarını karşılaştırır. Ayrıca 720p, 768p, 900p ve 1440p kopyalarında sayaç ve kenar kontrolünü sınar. Detonator’ın kolu veya gövdesi gizlendiğinde harita onaya geçmemelidir.

Kırmızı ödül mavi taşın önüne geçtiğinde F9 ve F7, taşın görünen kısmını kontrol eder. Kırmızı simge tek başına taş sayılmaz. Onaylı haritada sonradan bulunan taş listenin sonuna eklenir. Örneğin 13 taşlı kayıtta R14 olan taş, aynı haritayı yeni oturumda baştan taradığında R9 olabilir.

`--overlap <tam-TAB> <kaydırılmış-TAB> <işaretli-TAB> <çıktı>` ile iki simgenin ayrımını ve R5–R7 kayıtlarını sınayabilirsin. Kaydırılmış karede eski R13 etiketi sayacı kapatıyor. Test, etiketlerin yerleşimini denemek için aynı oturumdaki açık sayaç görüntüsünü kullanır. Oyunda okunamayan sayaç için bir sayı varsayılmaz.

[PoE 2 Wiki](https://www.poe2wiki.net/wiki/Map_overlay) açılmamış alanların mavi bir çizgiyle belirtildiğini anlatıyor. [Lolcohol’un Grand Expedition rehberine](https://mobalytics.gg/poe-2/profile/lolcohol/guides/grand-expeditions-and-logbooks) göre bu etkinlikte harita ve ödül simgeleri girişte açılabiliyor. [Rehberdeki harita örneği](https://cdn.mobalytics.gg/uploads/images/poe-2/Grand_Expedition_Minimap.png) ile oyuncunun yakından çektiği görüntüler karşılaştırıldı.

- **Harita eksik** uyarısı, örneğin TAB çizgisi veya simgeler ekranın altına taştığında görünür. İlk onay için haritanın tamamını ekrana sığdır. Yön tuşlarıyla okunaklı bir zemine kaydırabilirsin. Detonator ve sayacı gösterip tekrar F9’a bas. Sağ üstteki mini harita tek başına yeterli olmaz.
- **Kesik sarı halkalar** kontrol edilebilecek yerleri gösterir. Uygulama iki karede eşleşen mavi çizgileri ve çevrelerindeki harita çizgisini arar. En fazla beş bölgeyi öne çıkarır. Arka plan, saydamlık ve ölçek yanıltabilir. Halka sayısı açılmamış bölge sayısını vermez. Hiç halka görünmemesi de her yerin keşfedildiğini kanıtlamaz. Bu işaretler ödül ve rota puanına eklenmez.
- **Yeniden tarama** sırasında ortak sabit simgelerden haritanın kayması hesaplanır. Önceden görülen ve artık karakterin altında kalan simgeler aynı harita doğrulanırsa korunur. Açılan alanda yeni bir Remnant varsa tekrar onayladıktan sonra onun kitabını da F7 ile tara. Yeniden tarama eski keşif uyarılarını günceller. Görülmeyen arazinin şekli veya ödülü tahmin edilmez.
- R1–R9 simgeleri bu örnekteki Remnant’ları, X işaretleri haritaya özgü mekanikleri gösterir. Turkuaz kapı yeraltı girişini, kırmızı sandık Unique ödülünü, yıldız harita sandığını gösterir. **İşaretler** listesinde bir konum seçerek hangi patlayıcının onu kapsayacağını inceleyebilirsin. Bir ödül bir Remnant’a çok yakın olsa da ikisi ayrı sayılabilir.

## F7 ile taş eşleştirme

F9 önce bir önizleme gösterir. İşaretleri kontrol et ve **Shift+F9** ile onayla. F7 onay bekleyen haritaya kayıt yapmaz. TAB kapanınca çizimler gizlenir, onaylanan harita ve taşların R numaraları açık oturumda saklanır. Aynı haritayı kaydırıp tekrar açabilirsin. Yeni bir harita onaylandığında önceki kayıtlar silinir.

Sarı etiketler eksik, yeşil etiketler kayıtlı taşları gösterir. Panel her iki grubu numaralarıyla yazar. Örneğin **13/14** ve **Eksik R13** görüyorsan yalnızca R13 için kayıt gerekiyor. Ardışık taşlar R1–R12 biçiminde gösterilir.

F7’ye **ödül listesi açıkken** bas. TAB açık da kapalı da olabilir. Uygulama konumunu onayladığın haritayla eşleştirir. Sağ üstteki mini haritayı kullanırken kenara sabitlenen simgeleri dışarıda bırakır ve en az üç ortak simge arar. Büyük haritada oyuncunun turuncu işareti örtülürse ekran merkezini oyuncunun konumu saymaz.

Yan yana iki taşın ödülleri aynı olabilir. Bu durumda uygulama kitaptaki altın işaretli yuvayı, taşın üzerindeki çubuğun konumunu ve altın işaretini karşılaştırır. **R10 yakında · Kitap okunamadı** gibi bir mesaj görürsen konum bulunmuş ama ödül listesi okunamamış demektir. Taşın sağındaki kitap simgesine tıkla ve liste göründüğünde F7’ye bas. F9 ile yeniden harita taramana gerek yok.

**Kitap okundu · Taşı göster** mesajı gelirse mavi simgeye gel ve F7’ye tekrar bas. Simge örtülüyse kitabı kapatıp TAB’ı aç. İlgili mavi simgeye veya görünen R etiketine gel ve F7’ye bas. Harita kaydıysa etiketlerin yerleşmesini bekle. Uygulama ikinci görüntüde taşı doğrulamadan bekleyen kitabı kaydetmez.

Aynı haritada F9 ile tekrar tarama veya Shift+F9 ile onay sırasında bekleyen kitap ve seçilen satır korunur. F8, başka bir haritanın doğrulanması veya başka pencereye geçiş bekleyen kitabı temizler. Başka bir kitabı taradığında yalnızca son kitap bekler. Onaylanmış kayıtlar aynı haritada korunur.

## Liquid Verisium sonrası yenileme

[Liquid Verisium](https://poe2db.tw/us/Liquid_Verisium) kullandıktan sonra yeni tarif kitabı görünüyorsa F7’ye bas. KİŞİLER eşyanın kullanımını izlemez. Açık kitaptaki ödülleri okur. Konum belirsizse imleci TAB üzerindeki mavi Remnant simgesine götürüp F7’ye bas. Kayıtlı bir taşa farklı bir kitap okunduğunda, önceki seçim korunur. **R8 dolu · Kayıt korundu** mesajında kitap R13’e aitse R13 etiketine gel ve **F7** ile kaydet. Yalnızca R8’in ödüllerini gerçekten değiştirdiysen **Shift+F9** ile üzerine yaz. “R8 yenilendi” onayını kontrol et. Birden fazla taş değiştiyse her biri için tekrarla.

İsim, miktar, sıra, dalga sayısı veya aktarılan rün değişmişse önceki satır seçimi kaldırılır. Piyasa fiyatının değişmesi tek başına seçimi silmez. Başka taşların seçimi ve yerleştirilmiş patlayıcılar korunur. Tüm kayıtlar tamamlanınca kitabı kapatıp TAB’ı açık bırak. Kalan rota yeni bilgilerle hesaplanır. Kitap okunamazsa veya konum doğrulanamazsa önceki kayıt korunur. Yeni ödül yalnızca bir simge olarak görünüyorsa değeri güncellenmiş sayma. Rota tahminine Liquid Verisium maliyeti dahil edilmez.

## Rota nasıl okunur

Haritayı onayla, her kitabı F7 ile tara ve son kitabı kapatıp TAB’ı aç. Panelde üstte sıradaki yerleştirme, altta her Remnant için bir satır görünür. Her yeni rotada kararlar tekrar hesaplanır.

- **Hareket ederken** yardımcı haritanın küçük bir bölümündeki en az üç işaretin konumunu karşılaştırır. Eşleşme varsa halkalar, numaralar ve iz birlikte hareket eder. Hızlı kaydırmada konum belirsizse tam harita tekrar okunur. “Harita konumu doğrulanıyor” sırasında işaretler gizlenebilir. Eşleşme sağlanınca aynı iz geri gelir.
- **Hedef sarı halkanın merkezidir.** Yanındaki sayı patlayıcının sırasıdır. Sayacın üstünü oyun açıklaması kapatırsa imleci açıklamadan uzaklaştır. Harita eşleştiği sürece kalan noktalar son doğrulanmış planı gösterir. Yeniden F7 ile taş kaydetmen gerekmez.
- **Bağlantı** sonraki hedefe ulaşmak için gereken ara patlayıcıdır. Yardımcı komşu boş bağlantıyı da kaydırmayı dener. Ek patlayıcı harcamadan ve önceki hedefleri kaybetmeden alınabilen ödülleri arar. Remnant için fiyatın bilinmesi ve tahmini getirinin dalga maliyetini aşması gerekir. Mevcut yerleştirmeler değişmez.
- **Mavi** noktalar yerleştirdiğin patlayıcıların doğrulanmış konumlarıdır. Düz çizgi onları sırayla bağlar. **Sarı** nokta sıradaki öneri, **açık yeşil** noktalar daha sonraki önerilerdir. Örneğin ilk beş yerleştirmeden sonra mavi 1–5 ve sarı 6 görünür. R numaraları taşlara aittir.
- Yeşil önizleme tek başına sırayı ilerletmez. Kalan sayı düştüğünde uygulama TAB üzerinde yeni patlayıcı işareti arar. Birkaç kare kaçarsa aradaki konumları birlikte kontrol eder. Yerleştirme sırasında sonraki noktalar sabit kalır. Bir hedef alan dışında görünüyorsa uyarı gösterilir. Yeni plan için Yeniden hesapla’yı seç.
- **Yerleştirme doğrulanıyor** yazarsa sayacı ve son noktaları görünür tut. Harita eşleştiği sürece mavi iz ve son plandaki kalan halkalar görünür. Sarı halkanın merkezi hedefi, yanındaki sayı sırayı gösterir. Yeni işaret ve sayaç doğrulanana kadar sıra ilerlemez. Geri alma ve sıfır için iki tutarlı sayaç okuması gerekir. Son patlayıcıdan sonra iz görünür kalır.
- **F7 ile fiyat bakarken** yeni bir taş kaydetmen gerekmez. Kitabı kapatıp TAB’ı açtığında aynı haritayla eşleşen rota geri gelir. Yeni okuma farklıysa mevcut kayıt onayına kadar korunur. Panelde bir R numarası için değişiklik öneriliyorsa **Shift+F9** o kaydı değiştirir. Mevcut kaydı tutmak için **F8** kullan.
- **F8** tamamlanmış bir rotada önce açık fiyatları, bekleyen değişikliği veya yeni harita önizlemesini kapatır. Yalnız rota görünürken takibi duraklatır. Tekrar basarsan son onaylı harita eşleştiğinde devam eder. TAB tek başına bilerek duraklatılmış takibi başlatmaz.
- **F9** haritayı tekrar tarar. Taramayı TAB ile kesersen veya görüntü okunamazsa uygulama son onaylı haritayı yeniden arar. Yeni bir haritanın önizlemesi açıksa kabul etmek için **Shift+F9**, önceki rotaya dönmek için **F8** kullan.

- **Al #4** o taşın dördüncü patlamada hedeflendiğini gösterir. Aynı numarayı taşıyan iki satır görürsen ikisinin de yeşil alanda olduğunu kontrol et. **Var** daha önce yerleştirdiğin patlayıcının tahmini alanında kalan taşı gösterir. **Geç** bu rotanın dışında kalan taştır.
- **Satır**, F7 ile okunan tarifler arasındaki sıradır. Oyunda seçtiğin satıra yapılan tıklama görüldüyse o satır kullanılır. Aksi hâlde uygulama fiyatı bilinen seçenekler arasından dalga sayısını da hesaba katarak bir satır önerir. **Değer** o satırın toplam Chaos tahminidir. Çizgi, fiyatın bilinmediğini gösterir. Geçilen taşların değerleri toplama girmez.
- **Neden**, birlikte alınan taşları, düşük getiriye karşılık gelen dalgaları veya denenen rotalar arasındaki en belirgin puan farkını açıklar. “Alternatifte R14 eksik” ifadesi o taşı içeren ve taramada en yüksek puanı alan diğer rotada R14’ün bulunmadığını söyler. Farklı yerleşimler mümkün olabilir.
- **Rota farkı** aynı taşın kararı tersine döndüğünde denenen en iyi alternatif ile önerilen rotanın fiyatı bilinen tarif toplamları arasındaki farktır. Alternatifte birden çok taş ve hatta rota uzunluğu değişebilir. Örneğin R8’in değeri 5,66 C iken rota farkı +8,12 C olabilir. Bu farklar birbirine veya tahmini ödüle eklenmez.
- Liste ekrana sığmazsa veya sıradaki yerleştirmeyi örterse panel sayfalara ayrılabilir. Bekleyen bir kayıt değişikliği yoksa **Shift+F9** ile sonraki sayfaya geç. Son sayfadan sonra ilk sayfa açılır. Onay tuşunu değiştirdiysen panel kendi kısayolunu gösterir. Panel, mümkünse solda kalır. Haritayı kaydırdığında taşları örtmemek için köşe değiştirebilir.

### Panel tasarımı

29 Aralık 2026’da [POE Index](https://www.poeindex.com/expedition-planner) seçim özetini, [Gnejs](https://poe.gnejs.app/poe2/expedition/rumours) karşılaştırma tablosunu ve [Calcite List](https://developers.arcgis.com/calcite-design-system/components/list/) düz liste örneklerini inceledik. Amaç, oyuncunun haritayı kapatmadan hangi taşı hangi patlamaya dahil edeceğine ve gerekirse hangi ödülü kontrol edeceğine karar verebilmesi. Bunun için sıra numarasını üstte tuttuk, taşları R numarasına göre sıraladık ve durumları renklerle birlikte yazdık. Panel fareyi oyuna bıraktığı için sayfa değişimi mevcut onay tuşunu kullanır.

Hesaplanan toplam, rota kapsamındaki fiyatı bilinen tariflerin tahmini brüt değeridir. Sandık içeriği, diğer düşen eşyalar, harita maliyeti ve satış süresi bilinmiyor. Rota puanında yerleştirme sayısı, geri dönüş, tahmini dalga sayısı, sandıklar, özel alanlar ve sonraki patlamalara aktarılan rünler hesaba katılır. Bu puanlar piyasa fiyatına eklenmez. Arama sınırlı sayıda olasılık karşılaştırır. En yüksek getiriyi garanti etmez.

TAB üzerindeki yerleşim, kullanıcının paylaştığı Stagnant Basin görüntülerinden tahmin edildi. Uygulama 3B araziyi okuyamaz. Harita ölçeği değişirse halka ve uzaklıklar şaşabilir. Oyundaki yeşil alanı ve hangi işaretlerin aydınlandığını kontrol et. Konum kayarsa F8 ile durdur, haritayı görünür alana kaydır ve tekrar tarayıp onayla. İlerleme yalnızca aynı harita eşleştirilebilirse korunur. Yeni bir denemeye sıfırdan başlamak için yardımcıyı kapatıp aç.

## Harita onayı ve ilerleme paneli

29 Aralık 2026’da Windows üzerinde Grand Expedition oynayan bir kullanıcının fiyat taraması sırasında eksikleri görmesini ve önceki ödülleri korumasını inceledik. Başarı ölçütü, yanlış konumla karşılaşıldığında R8’in aynı kalması ve R13 kaydıyla 14/14’e ulaşılması.

- [POE Index](https://www.poeindex.com/expedition-planner) boş yuvaları ayrı gösteriyor ve çözülen seçimleri topluca kopyalatıyor. Burada onay bekleyen taslakla kayıtlı haritayı ayırdık. Kopyalama işlemi eklemedik.
- [Gnejs Rumours](https://poe.gnejs.app/poe2/expedition/rumours) arama alanı ve karşılaştırma tablosunda her öğeye bir ad ve derece veriyor. Oyunda küçük yazıyla uzun tablo yerine iki satırda R numaralarını grupluyoruz.
- [Calcite List](https://developers.arcgis.com/calcite-design-system/components/list/) düz ve gruplanmış listelerde simge ile metni bir arada gösteriyor. İki durum için renk ve metni birlikte kullandık. Panel oyunun fare tıklamalarını engellemediğinden seçim ve onay için mevcut klavye kısayolları korundu. Yeni animasyon eklenmedi.

## Yerel doğrulama

- `--motion <temiz-Lush-Isle> <9-yerleşim> <12-yerleşim> <çıktı>` iki TAB görüntüsündeki kaymayı ve kapalı sayacı denetler. Eski yardımcının mavi işaretleri yerleştirme geçmişi olarak kullanılır. 12 yerleştirmeden sonra 13–15’in görünmesi, hızlı kaydırma, farklı ekran boyutları ve tek ya da çift bağlantıyı kaydırmanın etkisi sınanır. Kaydedilen örnek görüntüde eski etiketleri tekrar çizmemek için aynı haritanın temiz görünümü kullanılır.

- Aynı içeriğe sahip iki yeni karede sayaç 18 ve yeşil halkanın alt kısmı ekran dışında. İmleç bilgisi olmadığı için yayın merkezine yakın dört konum denendi. Önizleme yerleştirme sayılmadı. Önceki haritanın 15 → 14 geçişi ile kaydırılmış görüntüsünde aynı ilk patlayıcı korundu.
- `--trail <9 taş listesi> <14 taş listesi> <18 kalan önizleme> <çıktı>` komutu yerel Windows testinde bu geçişleri ve dar ekranı kontrol eder. 18 → 17 → 16 için örnek işaret ve yapay sayaç kullanılır. 18 adımlık tam dizi, eksik kareler, geçici sayaç hatası, geri alma ve son yerleştirmeden sonra aynı haritayı onaylama benzetimle sınanır. Bu denemeler canlı oyundaki tüm yerleşimleri doğrulamaz.

- **1.7.6 TEST** ile ikinci haritadaki R13 kitabını, imleç R8 üzerindeyken denedik. Önceki uygulama R8’i değiştirdi ve sayaç 13/14 kaldı. Düzeltmeden sonra aynı denemede R8 korundu. R13’e işaret edilince o kitap kaydedildi ve sayaç 14/14 oldu. Kayıtlı görüntülerle sınandı. Canlı haritada henüz doğrulanmadı.

- 1.7.6 testinde R5 ve R6 yan yanayken F7 altı ödül satırını bekletti. Harita kaydırılıp F9 ile tekrar tarandı. Boş konumda F7 kayıt oluşturmadı. R5 simgesinde F7 ile seçilmiş ikinci satır kaydedildi. Başka bir denemede TAB kapanınca etiketler gizlendi. Harita kaydırılınca eski R13 etiketi reddedildi, güncel etikette F7 doğru kaydı oluşturdu ve R12 korundu. Kitap ve TAB açıkken R5’in etiketine gelerek doğrudan F7 ile kayıt da denendi. İlk F7’de R2, R3 ve R4 mini haritadan, yedi kitap büyük haritadan eşleşti. Dört yakın taşın elle eşleştirilmesi gerekti. Başarısız F9, Shift+F9 ve F8 de denendi. Testlerde oyuna tuş gönderilmeden kayıtlı ekran görüntüleri kullanıldı.

- 1.7.5 için ikinci Stagnant Basin yerleşimindeki 14 kitap iki farklı TAB görüntüsüne göre yeniden okundu. Üçüncü kitap mini haritada R3 ile eşleşti. Arka planın Trial ödül tablosuna benzemesi yüzünden atlanan altı satır artık okunuyor. On kitap kendiliğinden eşleşti. R5, R6, R13 ve R14 için kitap sırasına göre ilgili mavi simgeyi işaretleyen ikinci F7 işlemi testte canlandırıldı. Bu dört eşleşme otomatik doğrulama sayılmadı.
- 28 Aralık 2026 23.52 UTC fiyatlarıyla, tıklanmış bir satır varsaymadan, R1 → R5 + R6 → R8 → R11 → R12 + R14 → R13 → R10 için 18 yerleştirme, 30 tahmini dalga ve 62,85 C çıktı. Birlikte işaretlenen taşlar aynı patlamayı paylaşır. Her bağlantı ve hedef hesaplanan elipslere göre sınandı. Arazi uygunluğu, satırların oyunda onaylanması ve gerçek ödül canlı oyunda sınanmadı.
- Aynı arka plan, kitaplar ve fiyatlarla alınan 1919 × 1079 pencere görüntülerinde eski tek satır son iki taşı kesiyordu. Yeni panelde 14 karar tek sayfada göründü. 960 × 540 İngilizce görünümde üç sayfa, 40 satırlık denemede kısayolla ilerleme ve yeni hesapla ilk sayfaya dönüş doğrulandı. Kayıtlar, eksik tarama, fiyat bulunamaması ve yerleştirilmiş taşlar ayrıca kontrol edildi.

- 1.7.4 ile 18 patlayıcılı haritanın TAB kapalı iki kitap görüntüsü aynı R4 taşına eşleşti. Dört satır okundu. Yeniden tarama tek kaydı güncelledi ve harita kaydırılınca kayıt korundu. Başka bir harita bu kitabı otomatik kabul etmedi. Eksik, onay bekleyen ve onaylanmış harita, F7 ve rota aşamalarında TAB kapanışı ile elle eşleştirme ayrı Windows pencerelerinde sınandı. Canlı oyun testi yapılmadı.

- 1.7.3’te Yardımcılar bölümündeki düğmenin sol ve sağ tarafı tıklanarak açık ve kapalı durumları sınandı. Tab ile düğmeye ulaşıldı. Boşluk ve Enter durumu değiştirdi, Esc tercihi korudu. Türkçe ve İngilizce durum adları ile erişilebilirlik açıklaması kontrol edildi. Yükleme, sonuçsuz fiyat listesi, bağlantı hatası ve toparlanma sırasında seçim değişmedi. Testler gerçek Windows formlarında ayrı oturumda yapıldı.

- 1.7.2 ile eski sürümün hata mesajını içeren üçüncü Stagnant Basin görüntüsü de sınandı. 14 Remnant, 18 patlayıcı ve iki mor simge okundu. Kaydırılmış görünümle eşleşen 14 konumun numaraları korundu. TAB görünmeden başlayan taramada üçüncü görüntüyle doğrulama, farklı sürüm uyarısı, iptal ve çıkıştan sonra yeniden deneme ayrı test oturumlarında sınandı. Bu örnekler canlı oyundaki tüm arka planları kapsamaz.

- Ana pencere önce ve sonra aynı örnek fiyatlarla, 96 DPI ve 1920 × 1032 çalışma alanında karşılaştırıldı. Türkçe ve İngilizce, dar pencere, farklı ekran ölçekleri, klavye, yükleme, boş sonuç, hata, yeniden deneme, sistem tepsisi ve standart fiyat tarama testleri geçti. Son arayüz testi 163 karede 1.599 denetim yaptı.
- Ayrı Windows test penceresinde aynı haritaya ait 18 görüntü kullanıldı. Yerleştirme öncesi üç ve sonrası iki görünümün her birinde dokuz Remnant bulundu. Dokuz kitap doğru konumlarla eşleşti. 15’ten 14’e düşen sayaç, yeşil ve kırmızı önizlemeler, tekrar tarama, durdurma ve devam denendi. Geri alma benzetimle sınandı.
- Örnek veride ilk patlayıcı zaten yerleştirilmişken kalan 14 nokta R4 → R3 → R6 → R8 hedeflerine yöneldi. R5, R4 ile R6 arasında olsa da seçilen yolun dışında kaldı. Görüntüdeki fiyatlar eski örnek veridir. Fiyatlar ve seçimler değiştiğinde öneri de değişebilir.
- Beş ek yakın görüntü doğal boyutlarında denendi. Beş geniş görünümde 9 Remnant, 22 ödül işareti ve 3 özel alanın her biri referans konumuyla karşılaştırıldı. Konum toleransı 1080 yüksekliğindeki TAB haritasında dört pikseldi. R9’un dibindeki kırmızı işaret, koyu zemindeki normal ödül, portalın örttüğü nadir ödül ve yerleştirilen patlayıcı ayırt edildi. Türkçe ve İngilizce etiketlerin simgeleri veya birbirini kapatmadığı denetlendi.
- Mavi çizginin 53 × 29 piksellik yakın görüntüsünde bir olası keşif sınırı işaretlendi. Boş kare, yalın mavi çizgi, tek karelik parıltı ve eşleşmeyen harita sınandı. Açılmamış bölgenin oyundaki gerçek durumunu gösteren öncesi ve sonrası çifti henüz yok.
- İkinci Stagnant Basin yerleşiminde ortadaki ve kaydırılmış görüntülerin ikisinde de 18 patlayıcı ve 14 Remnant bulundu. 545 piksel sola, 42 piksel yukarı kaymada numaralar ve okuma korundu. Diğer yerleşime dönüldüğünde eski oturum taşınmadı. Mor simge, altın simge ve mavi ışık konum etiketi olarak gösterilir. Değerleri doğrulanmadığı için rotaya puan kazandırmazlar.
- R8’de farklı bir eski tarif varsayılarak gerçek kitap görüntüsü tekrar okutuldu. Diğer kayıtlar ve yerleştirme korunarak rota güncellendi. Canlı Liquid Verisium denemesi yapılmadı. Aynı görüntüler simge tanımayı ayarlamak için de kullanıldı. Farklı bölgelerde başarı oranı henüz ölçülmedi.

## Önceki canlı deneme ve kalan saha kontrolü

Son harita düzenlemesi verilen görüntülerle sınandı. Aşağıdaki canlı deneme önceki yapıya aittir.

- 29 Aralık 2026’da yerel Windows oturumunda ön plandaki 1920 × 1080 PoE 2 penceresinden iki kare karşılaştırıldı. Dokuz Remnant, bir Detonator, bir yerleştirilmiş patlayıcı ve 14 kalan hak okundu. Dokuz konumun tamamı referansla eşleşti. Oyun penceresine girdi gönderilmedi. Canlı görüntüler diske yazılmadı.
- Canlı konumlar ile daha önce sağlanan dokuz kitap aynı test oturumunda karşılaştırıldı. 28 Aralık 21.51 UTC tarihli fiyatlarla R4 → R3 → R6 → R8 sırası, 21 tahmini dalga ve 31,26 Chaos brüt tarif değeri çıktı. Oyundaki satır seçimleri ve düşen ödüller doğrulanmadı.
- Altı Remnant gösteren kesik örnek artık onaylanamıyor. Son sürümde bu denetim harita çizgisini ve ekran kenarındaki simgeleri birlikte kullanır. Görüntü dışında kalan her simgeyi saptayamaz. Sağ üstteki mini harita tek başına rota çizimini veya patlayıcı takibini başlatmaz. Sayaçta sıfır ve geri alma için ardışık iki okuma gerekir. Fiyat yenileme kayıtlı seçimleri korur ve eski hesaplamayı geçersiz kılar.
- 14 ek yerleştirme, yinelenen kareler ve geri alma benzetimle sınandı. 1.6.5 güncelleyicisinin kurulum, geri alma ve yarım indirmeyi reddetme yolları yerel test paketleriyle geçti. İnternetten dağıtım yapılmadı.
- Kalan saha kontrolünde ikinci patlayıcı için yeşil alan ile hedef işaretini karşılaştır. Yerleştirince 14 → 13 değişimini, geri alırsan 13 → 14 değişimini ve planın sabit kaldığını doğrula. R4 ve R6 arasında R5’in alan dışında kalıp kalmadığını kontrol et.

## Proje dosyaları

- `ExpeditionSurvey.cs`, `ExpeditionVision.cs`, `expedition-features.txt`, `Exchange.cs` harita, sayaç ve tarif algılamasını yürütür.
- `Expedition.cs`, `DigPlanner.cs` oturumu, seçimleri ve yerleştirme önerisini yönetir.
- `ExpeditionDashboard.cs`, `DigOverlay.cs`, `Main.cs`, `Shortcuts.cs`, `UpdateViews.cs` ana pencere, tuşlar ve oyun üstü gösterimi içerir.
- `Game.cs`, `Kisiler.csproj`, `Updates.cs`, Türkçe ve İngilizce kılavuzlar ile `tests` altındaki denetimler güncellendi.

Yerel tekrar testi Windows’ta `dotnet run --project tests/RepaintChecks.csproj -c Release -- --dig <liste> <çıktı>` ile çalışır. Liste satır başına bir dosya yolu içerir. Sırayla üç tam TAB görüntüsü, yerleştirmeden sonraki iki görüntü, R1–R9 kitapları, bir kısmi TAB, ardından TAB kapalıyken önizlemesiz, yeşil ve kırmızı görüntüler kullanılır. Kişisel ekran görüntüleri dağıtıma dahil edilmez.

Yakın görüntüler için `dotnet run --project tests/RepaintChecks.csproj -c Release -- --atlas <liste> <yakın-liste> <çıktı>` kullanılır. İkinci listede sırasıyla genel görünüm, sol alt, sağ alt, mavi çizgi ve koyu zemin görüntüsü bulunur. Bu denetim simgeleri, sınırları, etiket konumlarını ve taramaların birleştirilmesini sınar.

İkinci haritayı sınamak için `dotnet run --project tests/RepaintChecks.csproj -c Release -- --charges <ilk-görüntü> <kaydırılmış-görüntü> <liste> <çıktı>` kullanılır. Üçüncü dosya ilk harita görüntülerinin listesidir.

İkinci haritada kitapları sırasıyla karşılaştırmak için `dotnet run --project tests/RepaintChecks.csproj -c Release -- --books <liste> <çıktı>` kullanılır. İlk iki satır aynı haritanın tam TAB görüntüleridir. Ardından her R numarası için bir kitap gelir. Test, otomatik eşleşmeyen kitaplarda belirtilen sırayı kullanarak işaretlemeyi dener ve sonucu ayrı raporlar. Yerel fiyatlar değiştikçe rota ve değerler değişebilir.

Aynı 14 kitaplık listede `--auto-books <liste> <kitap-kapalı-R10> <çıktı>` seçeneği F9, Shift+F9 ve F7 tuşlarını karışık taş sırasıyla sınar. R10 için önce kitap kapalıyken uyarıyı kontrol eder. Sonra test penceresinde aynı mini haritayla önceki R10 kitabını birlikte gösterir. Gerçek TAB görüntüsündeki R10 kitabını tekrar tarayıp aynı kaydın güncellendiğini doğrular. `--pair <liste> <çıktı>` taş çubuklarındaki kitap düğmeleri örtülü olduğunda elle eşleştirmeyi sınar.

`--timing <liste> <kitap-kapalı-R10>` aynı görüntülerle F7 okumasını ve harita takibini ayrı ölçer. Isınma turu ve kitap kapalı örnek ortancaya katılmaz. Bu ölçüm ekran yakalama, panel çizimi, rota hesabı veya oyundaki FPS değerini kapsamaz. Uygulama takip sırasında onaylanmış haritayla en az beş taşın konumunu doğrulayabilirse simgelerin tümünü yeniden aramaz. Sayaç değiştiğinde veya taş eşleşmesi zayıf kaldığında ayrıntılı tarama yapılır.
