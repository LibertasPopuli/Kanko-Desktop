# Kanko Desktop

Bilgisayarın donanımını izleyen, dosya dönüştüren, telefonla dosya alıp gönderen ve kopyaladıklarını saklayan Windows uygulaması. Eski adı Kanko PC Hardware.

## Kurulum

[Son sürüm](https://github.com/LibertasPopuli/Kanko-Desktop/releases/latest) sayfasından `KankoPCHardware-win-Setup.exe` dosyasını indirip çalıştır. Yeni sürüm çıkınca uygulama haber verir.

Uygulama imzalı olmadığı için Windows "bilinmeyen yayıncı" uyarısı gösterebilir.

## Neler yapar

- Genel bakış: büyük saat, tarih ve tek satır durum; yaklaşan hatırlatıcı, geri sayım, çalan medya ve azalan cihaz pili yalnızca gerekince kart olarak çıkar
- Ekran kartı: sıcaklık, güç, voltaj, saat hızı, kullanım, fan
- İşlemci: toplam ve iş parçacığı başına kullanım ve saat hızı
- Bellek, disk (doluluk, hız, destekleniyorsa sıcaklık) ve ağ
- ARCTIC 10 kanallı USB fan kontrolcüsü: her fanın devri ve hız ayarı
- Tüm sensörlerin en düşük, en yüksek ve ortalama değerleri
- Takılı donanımın listesi
- Dizüstü bilgisayarın pili: doluluk, şarj durumu, kalan süre ve güç
- Bağlı kablosuz cihazlar ve pilleri: Bluetooth cihazlar, Logitech, Razer, SteelSeries, Corsair, HyperX ve JBL Quantum'un USB alıcılı birçok modeli, Xbox ve PlayStation kolları
- İsteğe bağlı: tepside çalışma, Windows ile açılma, oyun raporları, sayfalı mini pencere ve ekranın üstünde fareyle büyüyen, sayfalı ada; ikisinden de çalan müziği ve videoyu yönetme
- Pano geçmişi (isteğe bağlı): kopyalanan yazı, link ve resimler; arama ve sabitleme. Kayıtlar Windows hesabına bağlı şifreyle yalnızca bilgisayarda tutulur
- Zamanlayıcı ve hatırlatıcı: geri sayım, tekrarlanabilen hatırlatıcılar; bildirimler sağ altta, adada ya da mini pencerede
- Notlar: yazdıkça kaydedilen, şifreli saklanan notlar; adadan ve mini pencereden okunur
- Dosya dönüştürme: resim, PDF, Word, metin ve UYAP Doküman Editörü (UDF) dosyaları arasında; PDF'te sayfa silme, döndürme, sıralama, bölme, birleştirme, numara, damga, şifre ve verilen boyutun altına küçültme; TIFF sayfalarını ayırma, fotoğraftan konum bilgisini silme, belgelerdeki resimleri çıkarma. Uygulama penceresine, adaya ya da mini pencereye sürükleyip bırakılabilir. Her şey bilgisayarda yapılır, asıl dosya değişmez
- QR Transfer: telefonun kamerasıyla QR okutup aynı ağdaki iPhone ya da Android telefonlarla iki yönlü dosya aktarımı. Her telefon ayrı bir bağlantıdır, dosya yalnızca seçilen telefona gider. Telefona uygulama gerekmez, dosyalar internete çıkmaz. Kod 30 saniyede bir değişir; ilk kullanımda güvenlik duvarı kuralı için bir kez yönetici izni istenir
- Koyu görünüm (isteğe bağlı): sürekli ya da yalnızca güneş battıktan sonra
- Dört manzara: dağ, şehir, deniz ya da sade gökyüzü; hepsi bilgisayarın saatine göre değişir
- Türkçe ya da İngilizce: ilk açılışta sorulur, Ayarlar’dan istendiğinde değişir (metinler `src/wwwroot/en.js`, denetim `tools/dil.py`)
- FPS (isteğe bağlı, yönetici izni ister): Windows olay kayıtlarından ölçülür, oyuna müdahale edilmez

Uygulama donanımı yalnızca okur, ayarını değiştirmez. Oluşturduğu dosyalar `Belgeler\Kanko Desktop` içinde, araca göre ayrı klasörlerde durur.

İşlemci sıcaklığı, voltajı ve gücü ile anakart sıcaklığı isteğe bağlıdır. Açarsan [PawnIO](https://github.com/namazso/PawnIO.Setup) sürücüsü kurulur ve uygulama her açılışta yönetici izni ister. FACEIT hile koruması bu sürücüyü engelliyor.

## Geliştirme

- Derleme: `dotnet build src` (.NET 10 SDK)
- Arayüzü örnek veriyle denemek: `src/wwwroot` klasörünü yerel bir web sunucusunda aç
- Yeni sürüm: `src/KankoPCHardware.csproj` içindeki `<Version>` değerini artırıp `main` dalına gönder; GitHub Actions gerisini yapar. Kayda değer yenilikleri ve kılavuzdaki değişiklikleri `src/wwwroot/guide.js` dosyasına yaz; "Bu sürümde yeni" ekranı oradan çıkar

## Kullanılan açık kaynak projeler

[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0), [HidSharp](https://www.zer7.com/software/hidsharp) (Apache-2.0), [Velopack](https://github.com/velopack/velopack) (MIT), [PDFsharp](https://github.com/empira/PDFsharp) 6.2 (MIT), [PdfPig](https://github.com/UglyToad/PdfPig) (Apache-2.0), [PDFium](https://pdfium.googlesource.com/pdfium/) ([bblanchon derlemesi](https://github.com/bblanchon/pdfium-binaries), BSD-3-Clause ve Apache-2.0), [Magick.NET](https://github.com/dlemstra/Magick.NET) (Apache-2.0), [QRCoder](https://github.com/Shane32/QRCoder) (MIT), Microsoft WebView2, [Outfit](https://github.com/Outfitio/Outfit-Fonts) yazı tipi (OFL-1.1)

UDF biçimi için başvurulan: [uyap-udf](https://github.com/feelere/uyap-udf) (MIT)

Pil protokolleri için başvurulanlar: [openrazer](https://github.com/openrazer/openrazer), [battery-widget](https://github.com/frpmneto/battery-widget), [HaloBattery](https://github.com/HeyOkay/HaloBattery), [HeadsetControl](https://github.com/Sapd/HeadsetControl), [HyperHeadset](https://github.com/LennardKittner/HyperHeadset), [Solaar](https://github.com/pwr-Solaar/Solaar), [rivalcfg](https://github.com/flozz/rivalcfg), [OpenLinkHub](https://github.com/jurkovic-nikola/OpenLinkHub)
