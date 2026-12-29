'use strict';
// "Nasıl kullanılır" ve "Bu sürümde yeni" içerikleri.
// Yeni sürümde: kayda değer yenilik varsa news'in başına ekle, ilgili bölümü de guide'da güncelle. Yalnızca hata düzelten sürüm buraya yazılmaz, ekran da çıkmaz.
const news = [
  { version: '1.20.0', items: [[T('Yeni Genel bakış'), T('Büyük saat, tarih ve tek satır durum. Bir terslik olursa orada yazar, basınca ayrıntısı açılır.')], [T('Gerekince çıkan kartlar'), T('Yaklaşan hatırlatıcı, çalışan geri sayım, çalan müzik ya da video ve azalan cihaz pili altta belirir, işi bitince kaybolur.')], [T('Sıcaklıklar ve grafikler'), T('Hepsi eskisi gibi Uygulamalar’daki Donanım kutusunda.')]] },
  { version: '1.19.0', items: [[T('Manzara'), T('Arka planı seç: dağ, şehir, deniz ya da sade gökyüzü. Hepsinde güneş ve ay saate göre doğup batar.')], [T('Daha sade Ayarlar'), T('Seçenekler üç başlığa ayrıldı: Genel, Görünüm ve Donanım. Seçtiklerin aynen duruyor.')]] },
  { version: '1.18.0', items: [[T('Boyut'), T('Ada ve Mini pencere kutularındaki çubukla her birini ayrı ayrı büyüt ya da küçült.')], [T('Adanın yeri'), T('Ada artık altı yerde durabilir: üstte ya da altta, solda, ortada veya sağda. Uygulamalar’da Ada kutusundan seç.')], [T('Pencere yerini hatırlar'), T('Kanko’yu nerede ve hangi boyda bıraktıysan orada açılır.')]] },
  { version: '1.17.0', items: [[T('Sayfa yuvarlakları üstte'), T('Adada ve mini pencerede sayfa değiştirme yeri artık üstte ve sabit. Sayfa uzayıp kısalsa da fareyi oynatman gerekmez.')], [T('Saydamlık'), T('Ada ve Mini pencere kutularındaki çubukla her birinin saydamlığını ayrı ayarla.')]] },
  { version: '1.16.0', items: [[T('İngilizce'), T('Uygulama artık İngilizce de kullanılabilir. Ada, mini pencere, bildirimler ve telefonda açılan sayfa da birlikte değişir.')], [T('Dili değiştir'), T('Ayarlar’daki “Dil / Language” bölümünden istediğin an değiştir. Yazdığın notlar ve verdiğin adlar aynı kalır.')]] },
  { version: '1.15.0', items: [['Koyu görünüm', 'Karanlıkta göz yormaz. Uygulama, ada ve mini pencere birlikte koyulaşır, manzara yerinde kalır.'], ['Geceleri koyu', 'Güneş batınca kendiliğinden koyulaşır, doğunca normale döner. Açmak için Ayarlar’daki “Görünüm”e bak.']] },
  { version: '1.14.0', items: [['Notlar', 'Uygulamalar’daki yeni kutuda not tut. Yazdıkça kaydedilir, şifrelenir ve yalnızca bu bilgisayarda durur.'], ['Adada ve mini pencerede', 'Bir sayfaya “Notlar”ı ekle, notlarını oradan oku ve kopyala.'], ['Kutuları sırala', 'Uygulamalar’daki kutuları sürükleyip istediğin sıraya koy.']] },
  { version: '1.13.0', items: [['Zamanlayıcı ve hatırlatıcı', 'Uygulamalar’daki yeni kutuda geri sayım başlat ya da gün ve saat vererek hatırlatıcı kur. İstersen her gün, her hafta ya da her ay tekrarlansın.'], ['Bildirimler', 'Bildirimin sağ altta, adada ya da mini pencerede çıkmasını Ayarlar’dan seç. Birden fazlası da olur.'], ['Adada ve mini pencerede', 'Bir sayfaya “Zamanlayıcı”yı ekleyip oradan da geri sayım başlatabilirsin.']] },
  { version: '1.12.0', items: [['PDF işlemleri', 'Dönüştür’e PDF bırakınca “PDF işlemleri” düğmesi çıkar: sayfa sil, döndür, sırala, böl, birleştir, küçült; numara, “Ek-1” damgası ve şifre ekle.'], ['Resim, TIFF, Word ve UDF', 'Her dosya türünün kendi işlemleri var. Örneğin TIFF’in sayfalarını ayrı resimlere ayır ya da fotoğraftaki konum bilgisini sil.'], ['Daha sade Donanım', 'Bilgisayarında olmayan parçalar artık görünmez. Kablosuz cihaz pillerinin düğmesi Ayarlar’a taşındı.']] },
  { version: '1.11.0', items: [['Dizüstü pili', 'Dizüstü bilgisayarın pilini, kalan süresini ve şarj durumunu Donanım’da görürsün. İstersen adaya ve mini pencereye de ekleyebilirsin. Masaüstünde görünmez.']] },
  { version: '1.10.0', items: [['Medya', 'Spotify’da, YouTube’da ya da video oynatıcıda çalanı adadan ve mini pencereden yönet: durdur, geç, sar, sesini ayarla. Kullanmak için Uygulamalar’da Ada ya da Mini pencere kutusunu aç ve bir sayfaya “Medya”yı ekle.'], ['Sayfalı mini pencere', 'Mini pencereye de ada gibi sayfa ekleyebilirsin.'], ['Yeni sayfa geçişi', 'Yalnızca bulunduğun sayfanın adı yazar, ötekiler birer yuvarlaktır. Yuvarlağa tıkla ya da fare tekerleğini çevir.']] },
  { version: '1.9.0', items: [['QR Transfer', 'Telefonun kamerasıyla QR’ı okut, iPhone ya da Android ile bilgisayar arasında dosya alıp gönder.'], ['Saat ve tarih', 'Genel bakışta görünür, adaya ve mini pencereye de ayrı ayrı eklenebilir.'], ['Yeni ad, tek klasör', 'Uygulamanın adı artık Kanko Desktop. Oluşturduğu dosyalar Belgeler içindeki “Kanko Desktop” klasöründe, türüne göre ayrı durur.']] },
  { version: '1.8.0', items: [['Buzlu cam görünüm', 'Uygulama, ada ve mini pencere baştan çizildi. Arkadaki manzarada güneş ve ay bilgisayarının saatine göre doğup batar.'], ['Uygulamalar', 'Bütün araçlar tek sayfada birer kutu. Bastığın kutu büyür, ayarları da içindedir.'], ['Canlı genel bakış', 'Sıcaklık, bellek ve diskler açılışta karşında. Bir kutuya basınca ayrıntısı açılır.']] },
  { version: '1.7.0', items: [['Sade görünüm', 'Menü kısaldı, sıcaklık ve kullanım değerleri Donanım başlığında toplandı.'], ['Nasıl kullanılır', 'Her özelliğin adım adım anlatımı artık menüde.'], ['Düzenli ayarlar', 'Tek uzun sayfa yerine dört bölüm. Adaya ya da mini pencereye değer eklemek de kolaylaştı.']] },
  { version: '1.6.0', items: [['Dosya dönüştürme', 'PDF, Word, UDF, metin ve resimleri birbirine çevirir, PDF birleştirir ve küçültür.']] },
  { version: '1.5.0', items: [['Kanko Pano', 'Kopyaladıklarını saklar, arar ve sabitler.'], ['Sayfalı ada', 'Adaya kendi sayfalarını ekleyebilirsin.']] },
];

const sceneIsland = (at, body) => h('div', { class: 'isl' }, h('div', { class: 'isl-tabs' }, [T('Genel'), T('Pano'), T('Dönüştür'), T('Medya')].map((n, i) => i === at ? h('span', {}, n) : h('i'))), body);
const sceneValues = list => h('div', { class: 'isl-values' }, list.map(([k, v]) => h('div', {}, h('small', {}, k), h('b', {}, v))));
const guide = {
  home: { name: T('Genel bakış'), lead: T('Uygulamayı açınca gördüğün ekran. Saat, tarih ve bilgisayarın durumu hep burada.'),
    scene: () => h('div', { class: 'sc-home' }, h('strong', {}, '10:24'), h('span', {}, T('Her şey yolunda'))),
    steps: [T('Tarihin altındaki satır bilgisayarın durumudur. Bir parça çok ısınırsa, bellek ya da disk dolmak üzereyse orada yazar. Yazıya basınca ayrıntısı açılır.'), T('Kartlar yalnızca gerekince altta çıkar: bir hafta içindeki ilk hatırlatıcı, çalışan geri sayım, çalan müzik ya da video ve pili azalan cihaz.'), T('Sıcaklıkları ve grafikleri görmek için Uygulamalar’daki Donanım kutusunu aç.')],
    notes: [T('Arkadaki güneş ve ay bilgisayarının saatini izler: güneş öğlene doğru yükselir, batınca ay çıkar. Doğuş ve batış saatleri yaklaşıktır.')],
    go: () => [T('Genel bakışı aç'), () => open('home')] },
  apps: { name: T('Uygulamalar'), lead: T('Kanko’nun bütün araçları tek sayfada, her biri kendi kutusunda.'),
    scene: () => h('div', { class: 'sc-apps' }, ['swap', 'clip', 'game', 'island'].map(k => h('span', {}, icon(k)))),
    steps: [T('Bir kutuya bas, büyüyüp ayrıntılarını ve ayarlarını gösterir.'), T('Küçültmek için sol üstteki oka, Esc tuşuna ya da kutunun dışındaki boşluğa bas.'), T('Kutunun köşesindeki düğme o aracı açar ya da kapatır.')],
    go: () => [T('Uygulamaları aç'), () => open('apps')] },
  hw: { name: T('Donanım'), lead: T('Bilgisayarındaki parçaların sıcaklığı, kullanımı ve hızı, bir de dizüstünün ve kablosuz cihazların pili.'),
    scene: () => h('div', { class: 'sc-rows' }, [[T('İşlemci'), '54°', 24], [T('Ekran kartı'), '47°', 12], [T('Bellek'), '', 48]].map(([n, t, p]) => { const i = h('i'); i.style.width = p + '%'; return h('div', {}, h('b', {}, n), h('span', {}, t), h('span', { class: 'bar' }, i)); })),
    steps: [T('Özet bölümünde bütün parçalar alt alta durur. Bir satıra tıklayınca o parçanın grafikleri açılır.'), T('Piller bölümünde dizüstü bilgisayarının pili, kalan süresi ve şarj durumu yazar. Ayarlar’da “Pillerini göster”i açınca kablosuz fare, klavye ve kulaklığının pilini görürsün.'), T('Tümü bölümü bütün sensörlerin en düşük, en yüksek ve ortalama değerini gösterir.'), T('Parçalar bölümünde bilgisayarına takılı parçaların listesi var.'), T('Fanlar bölümünde fan adına tıklayıp “Alt sol” gibi bir ad verebilirsin.')],
    notes: [T('İşlemci ve anakart sıcaklığı sağ üstteki Ayarlar sayfasından ayrıca açılır. Bunun için küçük bir sürücü kurulur ve uygulama her açılışta yönetici izni ister.'), T('FACEIT hile koruması bu sürücüyü engelliyor. FACEIT oynuyorsan açma.')],
    go: () => [T('Donanımı aç'), () => open('hw')] },
  island: { name: T('Ada'), lead: T('Ekranın kenarında duran küçük gösterge. Fareyi götürünce büyür.'),
    scene: () => sceneIsland(0, sceneValues([[T('İşlemci'), '54°'], [T('Ekran kartı'), '47°'], [T('Bellek'), T('%48')]])),
    steps: [T('Fareyi adanın üstüne götür, ada açılır.'), T('Şeritte bulunduğun sayfanın adı yazar, yanındaki yuvarlaklar öteki sayfalardır. Geçmek için fare tekerleğini çevir ya da bir yuvarlağa tıkla. En son baktığın sayfa hatırlanır.'), T('Pano’yu eklediysen bir satırına tıklayınca kopyalanır.'), T('Dönüştür ya da QR Transfer’i eklediysen dosyayı adaya sürükleyip bırakabilirsin.'), T('Neyin görüneceğini ve sayfaları Uygulamalar’daki Ada kutusundan seçersin.'), T('Ne kadar büyük ve ne kadar saydam olacağını aynı kutudaki çubuklarla ayarla.')],
    notes: [T('Küçükken altındaki pencereye tıklamanı engellemez.'), T('Tam ekran oyun ve videoda gizlenir. Oyunda FPS görmek istersen “Tam ekranda gizle” seçeneğini kapat.'), T('Dosya sürüklerken Windows 11’in kendi paylaşım çubuğu adanın üstüne gelebilir. Windows ayarlarından kapatabilirsin.')],
    go: () => app.settings.island ? [T('Ada ayarlarını aç'), () => open('island')] : [T('Adayı aç ve dene'), () => send('set:island:1')], done: () => app.settings.island && T('Ada açık. Fareyi üstüne götür.') },
  mini: { name: T('Mini pencere'), lead: T('Seçtiğin değerleri hep üstte gösteren küçük pencere.'),
    scene: () => h('div', { class: 'sc-mini' }, [[T('İşlemci'), T('54°  %24')], [T('Ekran kartı'), T('47°  %12')], [T('Bellek'), T('%48')]].map(([k, v]) => h('div', {}, h('span', {}, k), h('b', {}, v)))),
    steps: [T('Fareyle sürükleyip istediğin yere, istersen ikinci monitöre koy. Yeri hatırlanır.'), T('Sayfa değiştirmek için üstünde fare tekerleğini çevir ya da üstteki yuvarlaklardan birine tıkla.'), T('Çift tıklayınca Kanko’nun ana penceresi açılır.'), T('Sağ tıklayıp kapatabilirsin.'), T('Sayfaları ve görünecekleri Uygulamalar’daki Mini pencere kutusundan seçersin. Saat, tarih, Pano, Dönüştür, QR Transfer ve Medya da eklenebilir.'), T('Ne kadar büyük ve ne kadar saydam olacağını aynı kutudaki çubuklarla ayarla.')],
    go: () => app.settings.mini ? [T('Mini pencere ayarlarını aç'), () => open('mini')] : [T('Mini pencereyi aç ve dene'), () => send('set:mini:1')], done: () => app.settings.mini && T('Mini pencere açık. Sürükleyip istediğin yere koy.') },
  media: { name: T('Medya'), lead: T('Bilgisayarda çalan müziği ya da videoyu adadan ve mini pencereden yönetirsin.'),
    scene: () => h('div', { class: 'sc-media' }, h('b', {}, T('Örnek Şarkı')), h('span', {}, T('Örnek Sanatçı')), h('span', { class: 'bar' }, h('i')), h('div', {}, h('small', {}, '1:12'), h('small', {}, '3:40'))),
    steps: [T('Uygulamalar’da Ada ya da Mini pencere kutusunu aç, istediğin sayfada “Medya”yı seç. Ona ayrı bir sayfa da ekleyebilirsin.'), T('Spotify’da bir şarkı, YouTube’da ya da video oynatıcıda bir video aç ve o sayfaya geç.'), T('Ortadaki düğme durdurur ve sürdürür, yanındakiler önceki ve sonraki parçaya geçer.'), T('Oynatma çubuğuna tıklayarak ya da sürükleyerek istediğin yere sar.'), T('Hoparlör simgesi sesi kapatır, yanındaki çubuk açıp kısar. Fareyi ses çubuğunun üstüne getirip tekerleği de çevirebilirsin.')],
    notes: [T('Ses çubuğu yalnızca çalan uygulamanın sesini değiştirir. Tarayıcıda bu, bütün sekmelerin sesidir.'), T('Birden fazla uygulama açıksa adının yanında “1/2” yazar. Üstüne basınca ötekine geçer.'), T('Soluk düğme, o uygulamanın bunu desteklemediğini gösterir. Örneğin tek bir YouTube videosunda önceki video olmayabilir.'), T('Windows’a ne çaldığını bildirmeyen eski oynatıcılar burada görünmez.')],
    go: () => app.settings.island ? [T('Ada ayarlarını aç'), () => open('island')] : [T('Adayı aç ve dene'), () => send('set:island:1')], done: () => app.settings.island && T('Ada açık. Şimdi bir sayfasına “Medya”yı ekle.') },
  convert: { name: T('Dönüştür'), lead: T('PDF, Word, UDF, metin ve resim dosyalarını birbirine çevirir.'),
    scene: () => h('div', { class: 'sc-conv' }, h('b', {}, T('Dava dilekçesi.docx')), h('div', {}, ['PDF', 'UDF', T('Metin')].map(n => h('span', {}, n)))),
    steps: [T('Dosyayı pencereye, adaya ya da mini pencereye sürükleyip bırak. İstersen tıklayıp seç.'), T('Hangi türe çevirmek istediğine bas.'), T('Sonucu “Aç” ya da “Klasörde göster” ile bul. Dosyalar Belgeler, Kanko Desktop içindeki “Dönüştürülenler” klasörüne kaydedilir.'), T('“PDF işlemleri” gibi dosyaya özel düğmeye basınca sayfaların çıkar. Tıklayarak seç; döndür, sil ya da sürükleyip sırala, sonra kaydet. Yanlışlıkla bastıysan “Geri” dönüştürmeye döner.'), T('Birden fazla dosya ekleyip aynı yerden “Tek PDF yap” ile birleştirebilirsin.'), T('Sayfa numarası, “Ek-1” damgası, şifre ve boyut sınırı kaydederken seçilir.')],
    notes: [T('Asıl dosyan değişmez, hiçbir şey internete gönderilmez.'), T('PDF’e koyduğun şifreyi bir yere yaz, unutulursa dosya açılamaz.'), T('E-imza dönüştürülen kopyaya geçmez. İmzalı asıl dosyayı sakla.'), T('Oluşan UDF dosyasını göndermeden önce UYAP Editör’de aç ve kontrol et.'), T('PDF’ten Word ya da UDF’ye çevirince yazılar gelir ama düzen kayabilir. Taranmış belgelerin yazısı alınamaz.'), T('Eski Word (.doc), .rtf ve .odt dosyaları için bilgisayarda Microsoft Word kurulu olmalı.')],
    go: () => [T('Dönüştürmeyi dene'), () => open('convert')] },
  send: { name: 'QR Transfer', lead: T('Telefonunla bilgisayar arasında kablosuz dosya taşır. iPhone ve Android’de çalışır.'),
    scene: () => h('div', { class: 'sc-send' }, h('span', { class: 'sc-qr' }, icon('qr')), h('div', {}, h('b', {}, T('Dosyayı bırak')), h('span', {}, T('QR’ı telefonla okut')), h('span', {}, T('Telefonda “İndir”e bas')))),
    steps: [T('“QR göster”e bas. İlk seferde Windows bir kez yönetici izni ister.'), T('Telefonun kamerasını QR’a tut ve çıkan bağlantıya dokun.'), T('Telefona göndermek için dosyayı QR Transfer’e bırak, telefondaki sayfada “İndir”e bas.'), T('Bilgisayara göndermek için telefondaki sayfada “Dosya ya da fotoğraf seç”e bas. Gelenler Belgeler, Kanko Desktop içindeki “QR Transfer” klasörüne kaydedilir.'), T('İşin bitince “Bitir”e bas. 10 dakika kullanılmazsa kendiliğinden kapanır.')],
    notes: [T('QR 30 saniyede bir yenilenir, üstüne basınca hemen değişir. Okutan telefon kod değişse de bağlı kalır.'), T('Telefon ve bilgisayar aynı ağda olmalı. Misafir ağı ya da açık bir VPN bağlantıyı engelleyebilir.'), T('Dosyalar internete çıkmaz, ama ağ içinde ayrıca şifrelenmez. Müvekkil belgelerini kafe ya da otel ağında aktarma.'), T('Tek seferde yüzlerce fotoğraf gönderebilirsin. Aktarım bitene kadar telefonun ekranı açık kalsın. Bağlantı koparsa kalanlar, telefon ağa dönünce sürer.'), T('iPhone’da inen dosyalar Dosyalar uygulamasına gider. Bir resmi Fotoğraflar’a almak için “Aç”a bas, sonra resme basılı tut.'), T('Adaya ve mini pencereye de eklenebilir.')],
    go: () => [T('QR Transfer’i aç'), () => open('send')] },
  clip: { name: T('Pano'), lead: T('Kopyaladığın yazı, link ve resimleri saklar. Eskisini bulup yeniden kullanırsın.'),
    scene: () => h('div', { class: 'sc-clip' }, [[T('Sayın müvekkil, duruşma günü 14 Ocak'), T('2 dk')], ['uyap.gov.tr', T('9 dk')], [T('Saygılarımla, Av. Örnek Örnekoğlu'), T('Sabit')]].map(([t, w]) => h('div', {}, h('span', {}, t), h('small', {}, w)))),
    steps: [T('Önce Pano’yu aç. Sonra her zamanki gibi kopyala, kayıtlar kendiliğinden oluşur.'), T('Bir kayda tıkla, sonra istediğin yere Ctrl+V ile yapıştır.'), T('Sık kullandığın metinleri “Sabitle”. Sabitlenenler süresi dolunca silinmez.'), T('Arama kutusuna birkaç harf yazarak eski bir kaydı bul.')],
    notes: [T('Kayıtlar şifrelenir ve yalnızca bu bilgisayarda durur.'), T('Parola yöneticilerinin gizli işaretlediği kopyalar kaydedilmez, ama elle kopyaladığın bir parola kaydedilir. Onu “Sil” ile kaldırabilirsin.'), T('Hassas bir iş yaparken “Duraklat” düğmesini kullan.'), T('Yazılar biçimsiz saklanır: kalın yazı ve renk geri gelmez.')],
    go: () => app.settings.clip ? [T('Pano’yu göster'), () => open('clip')] : [T('Pano’yu aç ve dene'), () => { send('set:clip:1'); open('clip'); }] },
  timer: { name: T('Zamanlayıcı'), lead: T('Geri sayım yapar, istediğin gün ve saatte hatırlatır.'),
    scene: () => sceneValues([[T('Çay'), '4:32'], [T('Duruşma'), T('Yarın 10.30')]]),
    steps: [T('Geri sayım için hazır sürelerden birine bas ya da dakikayı yazıp “Başlat”a bas.'), T('Hatırlatıcı için ne olduğunu yaz, günü ve saati seç, “Ekle”ye bas. Tekrarlanmasını da seçebilirsin.'), T('Ayarlar’daki Bildirimler bölümünden nereden haber vereceğini seç: sağ alt, ada, mini pencere ya da birkaçı.'), T('Vakti gelince adada ve mini pencerede “Tamam” diyene kadar durur. “5 dk ertele” ile sonraya bırakabilirsin.'), T('Adanın ya da mini pencerenin bir sayfasına “Zamanlayıcı”yı eklersen geri sayımı oradan da başlatırsın.')],
    notes: [T('Yalnızca Kanko açıkken çalışır. Pencereyi kapatınca da sürmesi için Ayarlar’dan “Tepside çalış”ı aç.'), T('Kanko kapalıyken kaçan hatırlatıcı, açılınca gösterilir. Kaçırmaman gereken süreler için tek başına buna güvenme.'), T('Oyun ya da video bir ekranı kaplıyorsa oradaki ada ve mini pencere bitmesini bekler.'), T('Hatırlatıcıların şifrelenir ve yalnızca bu bilgisayarda durur. Ada ya da mini pencerede çıkan yazı ekranını paylaşırken görünür.')],
    go: () => [T('Zamanlayıcıyı aç'), () => open('timer')] },
  notes: { name: T('Notlar'), lead: T('Aklındakileri yazar, adadan ve mini pencereden okursun.'),
    scene: () => sceneValues([[T('Duruşma hazırlığı'), T('3 satır')], [T('Alınacaklar'), T('1 satır')]]),
    steps: [T('“Yeni not”a basıp yaz. İlk satır notun başlığı olur, yazdıkça kaydedilir.'), T('Önemli notu “Sabitle” ile başta tut.'), T('“Hatırlatıcı kur” notun başlığını Zamanlayıcı’ya taşır, sen günü ve saati seçersin.'), T('Adanın ya da mini pencerenin bir sayfasına “Notlar”ı ekle. Nota basınca açılır, “Kopyala” ile yazısını alırsın.')],
    notes: [T('Notlar Windows hesabına bağlı şifreyle yalnızca bu bilgisayarda durur. Bilgisayarı sıfırlarsan ya da değiştirirsen geri gelmez.'), T('Silinen not geri alınamaz.'), T('Adada ya da mini pencerede açık duran not, ekranını paylaşırken görünür.')],
    go: () => [T('Notları aç'), () => open('notes')] },
  games: { name: T('Oyun'), lead: T('Oyundan sonra süre, sıcaklık, güç ve FPS özeti çıkarır.'),
    scene: () => sceneValues([[T('Süre'), T('1 sa 48 dk')], ['FPS', '231'], [T('Ekran kartı'), '66°']]),
    steps: [T('Oyun raporunu aç. CS2, LoL, World of Tanks, PUBG gibi yaygın oyunlar kendiliğinden tanınır.'), T('En az 2 dakika oyna. Oyunu kapatınca rapor Oyun kutusuna gelir.'), T('Listede olmayan bir oyunu aynı kutunun altından ekleyebilirsin.'), T('FPS görmek için adaya ya da mini pencereye FPS değerini ekle.')],
    notes: [T('Oyunlar yalnızca çalışan programların adından tanınır, oyuna dokunulmaz.'), T('FPS ölçümü yönetici izni ister.')],
    go: () => app.settings.report ? [T('Raporları göster'), () => open('game')] : [T('Oyun raporunu aç'), () => send('set:report:1')], done: () => app.settings.report && T('Oyun raporu açık.') },
  settings: { name: T('Ayarlar ve güncelleme'), lead: T('Uygulamanın geneliyle ilgili seçenekler sağ üstteki Ayarlar’dadır. Her aracın kendi ayarı kendi kutusunda durur.'),
    scene: () => h('div', { class: 'sc-set' }, [[T('Tepside çalış'), true], [T('Windows ile birlikte aç'), false]].map(([n, on]) => h('div', {}, h('span', {}, n), h('i', { class: on ? 'on' : null })))),
    steps: [T('“Tepside çalış” açıkken pencereyi kapatsan da uygulama saatin yanındaki simgede sürer. Ada, mini pencere ve Pano için bunu açman iyi olur.'), T('Tamamen kapatmak için simgeye sağ tıklayıp “Çıkış”ı seç.'), T('Ayarlar’daki “Görünüm”den manzarayı seç ve uygulamayı koyulaştır. “Geceleri koyu” güneş batınca kendiliğinden koyulaştırır.'), T('Yeni sürüm çıkınca üstte bir şerit görünür. “İndir ve yeniden başlat”a basman yeterli, ayarların ve kayıtların korunur.'), T('Dili Ayarlar’daki “Dil / Language” bölümünden değiştirebilirsin.'), T('Bir seçeneğin yanındaki “?” işareti daha uzun açıklamasını gösterir.')],
    go: () => [T('Ayarları aç'), () => open('settings')] },
};

function guidePage() {
  const keys = Object.keys(guide), at = keys.indexOf(app.guide), g = guide[app.guide], next = keys[at + 1], [label, act] = g.go(), done = g.done?.();
  const go = k => { app.guide = k; open('guide'); };
  return [h('div', { class: 'guide' },
    h('div', { class: 'toc' }, h('p', {}, T('Nasıl kullanılır?')), keys.map(k => h('button', { id: 'g-' + k, 'aria-current': k === app.guide && 'true', onclick: () => go(k) }, guide[k].name))),
    h('article', {}, h('h2', {}, g.name), h('p', { class: 'lead' }, g.lead), h('div', { class: 'scene', 'aria-hidden': 'true' }, g.scene()),
      h('ol', {}, g.steps.map(t => h('li', {}, t))),
      g.notes ? [h('h3', {}, T('Bilmen iyi olur')), h('ul', {}, g.notes.map(t => h('li', {}, t)))] : null,
      done ? h('p', { class: 'done', role: 'status' }, done) : null,
      h('div', { class: 'actions' }, h('button', { class: 'btn main', id: 'g-try', onclick: act }, label), next ? h('button', { class: 'btn', id: 'g-next', onclick: () => go(next) }, T`Sonraki: ${guide[next].name}`) : null)))];
}

const newer = (a, b) => { const x = a.split('.').map(Number), y = b.split('.').map(Number); for (let i = 0; i < 3; i++) if ((x[i] || 0) !== (y[i] || 0)) return (x[i] || 0) > (y[i] || 0); return false; };
/** İlk kurulumda karşılama, güncellemeden sonra yenilikler. again: Ayarlar'dan yeniden açıldı. */
function welcome(again) {
  const el = document.getElementById('welcome'), missed = again ? news.slice(0, 1) : app.first ? [] : news.filter(n => newer(n.version, app.seen));
  if (!app.first && !missed.length) { if (app.seen !== app.version) send('seen'); return; }
  // İlk kurulumda önce dil sorulur; o dil zaten seçiliyse sayfa yeniden yüklenmez.
  if (app.first && !again && !app.language) {
    const choose = k => { app.language = k; send('language:' + k); if (!host && k !== LANG) setLanguage(k); else if (!host) welcome(); };
    el.replaceChildren(h('div', { class: 'g' }, h('div', { class: 'brand' }, 'Kanko Desktop'), h('h1', { id: 'welcome-title' }, 'Hangi dilde devam edelim?'), h('p', { class: 'lead', lang: 'en' }, 'Which language would you like?'),
      h('div', { class: 'actions' }, [['tr', 'Türkçe'], ['en', 'English']].map(([k, n]) => h('button', { class: 'btn big', id: 'w-' + k, lang: k, onclick: () => choose(k) }, n)))));
    el.hidden = false; [document.getElementById('top'), document.querySelector('main')].forEach(x => { x.inert = true; }); el.focus();
    return;
  }
  const rest = [document.getElementById('top'), document.querySelector('main')];
  const close = page => { send('seen'); app.first = false; app.seen = app.version; el.hidden = true; rest.forEach(x => { x.inert = false; }); if (page) { app.guide = 'home'; open(page); } };
  const buttons = (first, second) => h('div', { class: 'actions' }, h('button', { class: 'btn main big', id: 'w-first', onclick: first[1] }, first[0]), h('button', { class: 'btn big', id: 'w-second', onclick: second[1] }, second[0]));
  if (app.first && !again) el.replaceChildren(h('div', { class: 'g' }, h('div', { class: 'brand' }, 'Kanko Desktop'), h('h1', { id: 'welcome-title' }, T('Bilgisayarın ve dosyaların tek yerde.')), h('p', { class: 'lead' }, T('Neyin nerede olduğunu kısaca göstereyim. Geçersen sonra sağ üstteki Yardım’dan da bakabilirsin.')),
    buttons([T('Nasıl kullanılır?'), () => close('guide')], [T('Geç'), () => close()])));
  else el.replaceChildren(h('div', { class: 'g wide' }, h('div', { class: 'brand' }, T`Sürüm ${app.version.split('.').slice(0, 2).join('.')}`), h('h1', { id: 'welcome-title' }, T('Bu sürümde yeni')),
    h('dl', { class: 'news' }, missed.flatMap(n => n.items).map(([k, t]) => [h('dt', {}, k), h('dd', {}, t)]).flat()),
    buttons([T('Devam et'), () => close()], [T('Nasıl kullanılır?'), () => close('guide')])));
  el.hidden = false; rest.forEach(x => { x.inert = true; });
  el.focus();
}
