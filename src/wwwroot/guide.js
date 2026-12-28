'use strict';
// "Nasıl kullanılır" ve "Bu sürümde yeni" içerikleri.
// Yeni sürümde: kayda değer yenilik varsa news'in başına ekle, ilgili bölümü de guide'da güncelle. Yalnızca hata düzelten sürüm buraya yazılmaz, ekran da çıkmaz.
const news = [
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

const sceneIsland = (at, body) => h('div', { class: 'isl' }, body, h('div', { class: 'isl-tabs' }, ['Genel', 'Pano', 'Dönüştür', 'Medya'].map((n, i) => i === at ? h('span', {}, n) : h('i'))));
const sceneValues = list => h('div', { class: 'isl-values' }, list.map(([k, v]) => h('div', {}, h('small', {}, k), h('b', {}, v))));
const guide = {
  home: { name: 'Genel bakış', lead: 'Uygulamayı açınca gördüğün ekran. Bilgisayarın durumunu bir bakışta gösterir.',
    scene: () => h('div', { class: 'sc-home' }, h('strong', {}, '54°'), h('span', {}, 'İşlemci serin, ekran kartı 47 derece')),
    steps: ['Büyük sayı işlemcinin sıcaklığıdır. Ek sensörler kapalıysa yerine ekran kartının sıcaklığı görünür.', 'Bir parça çok ısınırsa, disk dolmak üzereyse ya da kablosuz bir cihazın pili azalırsa sağ üstte uyarı çıkar. Uyarıya basınca ayrıntısı açılır.', 'Kutulardan birine basınca kutu büyür ve ayrıntısını gösterir.'],
    notes: ['Arkadaki güneş ve ay bilgisayarının saatini izler: güneş öğlene doğru yükselir, batınca ay çıkar. Doğuş ve batış saatleri yaklaşıktır.'],
    go: () => ['Genel bakışı aç', () => open('home')] },
  apps: { name: 'Uygulamalar', lead: 'Kanko’nun bütün araçları tek sayfada, her biri kendi kutusunda.',
    scene: () => h('div', { class: 'sc-apps' }, ['swap', 'clip', 'game', 'island'].map(k => h('span', {}, icon(k)))),
    steps: ['Bir kutuya bas, büyüyüp ayrıntılarını ve ayarlarını gösterir.', 'Küçültmek için sol üstteki oka, Esc tuşuna ya da kutunun dışındaki boşluğa bas.', 'Kutunun köşesindeki düğme o aracı açar ya da kapatır.'],
    go: () => ['Uygulamaları aç', () => open('apps')] },
  hw: { name: 'Donanım', lead: 'Bilgisayarındaki parçaların sıcaklığı, kullanımı ve hızı, bir de dizüstünün ve kablosuz cihazların pili.',
    scene: () => h('div', { class: 'sc-rows' }, [['İşlemci', '54°', 24], ['Ekran kartı', '47°', 12], ['Bellek', '', 48]].map(([n, t, p]) => { const i = h('i'); i.style.width = p + '%'; return h('div', {}, h('b', {}, n), h('span', {}, t), h('span', { class: 'bar' }, i)); })),
    steps: ['Özet bölümünde bütün parçalar alt alta durur. Bir satıra tıklayınca o parçanın grafikleri açılır.', 'Piller bölümünde dizüstü bilgisayarının pili, kalan süresi ve şarj durumu yazar. Ayarlar’da “Pillerini göster”i açınca kablosuz fare, klavye ve kulaklığının pilini görürsün.', 'Tümü bölümü bütün sensörlerin en düşük, en yüksek ve ortalama değerini gösterir.', 'Parçalar bölümünde bilgisayarına takılı parçaların listesi var.', 'Fanlar bölümünde fan adına tıklayıp “Alt sol” gibi bir ad verebilirsin.'],
    notes: ['İşlemci ve anakart sıcaklığı sağ üstteki Ayarlar sayfasından ayrıca açılır. Bunun için küçük bir sürücü kurulur ve uygulama her açılışta yönetici izni ister.', 'FACEIT hile koruması bu sürücüyü engelliyor. FACEIT oynuyorsan açma.'],
    go: () => ['Donanımı aç', () => open('hw')] },
  island: { name: 'Ada', lead: 'Ekranın üst ortasında duran küçük gösterge. Fareyi götürünce büyür.',
    scene: () => sceneIsland(0, sceneValues([['İşlemci', '54°'], ['Ekran kartı', '47°'], ['Bellek', '%48']])),
    steps: ['Fareyi ekranın üst ortasına götür, ada açılır.', 'Altta bulunduğun sayfanın adı yazar, yanındaki yuvarlaklar öteki sayfalardır. Geçmek için fare tekerleğini çevir ya da bir yuvarlağa tıkla. En son baktığın sayfa hatırlanır.', 'Pano’yu eklediysen bir satırına tıklayınca kopyalanır.', 'Dönüştür ya da QR Transfer’i eklediysen dosyayı adaya sürükleyip bırakabilirsin.', 'Neyin görüneceğini ve sayfaları Uygulamalar’daki Ada kutusundan seçersin.'],
    notes: ['Küçükken altındaki pencereye tıklamanı engellemez.', 'Tam ekran oyun ve videoda gizlenir. Oyunda FPS görmek istersen “Tam ekranda gizle” seçeneğini kapat.', 'Dosya sürüklerken Windows 11’in kendi paylaşım çubuğu adanın üstüne gelebilir. Windows ayarlarından kapatabilirsin.'],
    go: () => app.settings.island ? ['Ada ayarlarını aç', () => open('island')] : ['Adayı aç ve dene', () => send('set:island:1')], done: () => app.settings.island && 'Ada açık. Fareyi ekranın üst ortasına götür.' },
  mini: { name: 'Mini pencere', lead: 'Seçtiğin değerleri hep üstte gösteren küçük pencere.',
    scene: () => h('div', { class: 'sc-mini' }, [['İşlemci', '54°  %24'], ['Ekran kartı', '47°  %12'], ['Bellek', '%48']].map(([k, v]) => h('div', {}, h('span', {}, k), h('b', {}, v)))),
    steps: ['Fareyle sürükleyip istediğin yere, istersen ikinci monitöre koy. Yeri hatırlanır.', 'Sayfa değiştirmek için üstünde fare tekerleğini çevir ya da alttaki yuvarlaklardan birine tıkla.', 'Çift tıklayınca Kanko’nun ana penceresi açılır.', 'Sağ tıklayıp kapatabilirsin.', 'Sayfaları ve görünecekleri Uygulamalar’daki Mini pencere kutusundan seçersin. Saat, tarih, Pano, Dönüştür, QR Transfer ve Medya da eklenebilir.'],
    go: () => app.settings.mini ? ['Mini pencere ayarlarını aç', () => open('mini')] : ['Mini pencereyi aç ve dene', () => send('set:mini:1')], done: () => app.settings.mini && 'Mini pencere açık. Sürükleyip istediğin yere koy.' },
  media: { name: 'Medya', lead: 'Bilgisayarda çalan müziği ya da videoyu adadan ve mini pencereden yönetirsin.',
    scene: () => h('div', { class: 'sc-media' }, h('b', {}, 'Örnek Şarkı'), h('span', {}, 'Örnek Sanatçı'), h('span', { class: 'bar' }, h('i')), h('div', {}, h('small', {}, '1:12'), h('small', {}, '3:40'))),
    steps: ['Uygulamalar’da Ada ya da Mini pencere kutusunu aç, istediğin sayfada “Medya”yı seç. Ona ayrı bir sayfa da ekleyebilirsin.', 'Spotify’da bir şarkı, YouTube’da ya da video oynatıcıda bir video aç ve o sayfaya geç.', 'Ortadaki düğme durdurur ve sürdürür, yanındakiler önceki ve sonraki parçaya geçer.', 'Oynatma çubuğuna tıklayarak ya da sürükleyerek istediğin yere sar.', 'Hoparlör simgesi sesi kapatır, yanındaki çubuk açıp kısar. Fareyi ses çubuğunun üstüne getirip tekerleği de çevirebilirsin.'],
    notes: ['Ses çubuğu yalnızca çalan uygulamanın sesini değiştirir. Tarayıcıda bu, bütün sekmelerin sesidir.', 'Birden fazla uygulama açıksa adının yanında “1/2” yazar. Üstüne basınca ötekine geçer.', 'Soluk düğme, o uygulamanın bunu desteklemediğini gösterir. Örneğin tek bir YouTube videosunda önceki video olmayabilir.', 'Windows’a ne çaldığını bildirmeyen eski oynatıcılar burada görünmez.'],
    go: () => app.settings.island ? ['Ada ayarlarını aç', () => open('island')] : ['Adayı aç ve dene', () => send('set:island:1')], done: () => app.settings.island && 'Ada açık. Şimdi bir sayfasına “Medya”yı ekle.' },
  convert: { name: 'Dönüştür', lead: 'PDF, Word, UDF, metin ve resim dosyalarını birbirine çevirir.',
    scene: () => h('div', { class: 'sc-conv' }, h('b', {}, 'Dava dilekçesi.docx'), h('div', {}, ['PDF', 'UDF', 'Metin'].map(n => h('span', {}, n)))),
    steps: ['Dosyayı pencereye, adaya ya da mini pencereye sürükleyip bırak. İstersen tıklayıp seç.', 'Hangi türe çevirmek istediğine bas.', 'Sonucu “Aç” ya da “Klasörde göster” ile bul. Dosyalar Belgeler, Kanko Desktop içindeki “Dönüştürülenler” klasörüne kaydedilir.', '“PDF işlemleri” gibi dosyaya özel düğmeye basınca sayfaların çıkar. Tıklayarak seç; döndür, sil ya da sürükleyip sırala, sonra kaydet. Yanlışlıkla bastıysan “Geri” dönüştürmeye döner.', 'Birden fazla dosya ekleyip aynı yerden “Tek PDF yap” ile birleştirebilirsin.', 'Sayfa numarası, “Ek-1” damgası, şifre ve boyut sınırı kaydederken seçilir.'],
    notes: ['Asıl dosyan değişmez, hiçbir şey internete gönderilmez.', 'PDF’e koyduğun şifreyi bir yere yaz, unutulursa dosya açılamaz.', 'E-imza dönüştürülen kopyaya geçmez. İmzalı asıl dosyayı sakla.', 'Oluşan UDF dosyasını göndermeden önce UYAP Editör’de aç ve kontrol et.', 'PDF’ten Word ya da UDF’ye çevirince yazılar gelir ama düzen kayabilir. Taranmış belgelerin yazısı alınamaz.', 'Eski Word (.doc), .rtf ve .odt dosyaları için bilgisayarda Microsoft Word kurulu olmalı.'],
    go: () => ['Dönüştürmeyi dene', () => open('convert')] },
  send: { name: 'QR Transfer', lead: 'Telefonunla bilgisayar arasında kablosuz dosya taşır. iPhone ve Android’de çalışır.',
    scene: () => h('div', { class: 'sc-send' }, h('span', { class: 'sc-qr' }, icon('qr')), h('div', {}, h('b', {}, 'Dosyayı bırak'), h('span', {}, 'QR’ı telefonla okut'), h('span', {}, 'Telefonda “İndir”e bas'))),
    steps: ['“QR göster”e bas. İlk seferde Windows bir kez yönetici izni ister.', 'Telefonun kamerasını QR’a tut ve çıkan bağlantıya dokun.', 'Telefona göndermek için dosyayı QR Transfer’e bırak, telefondaki sayfada “İndir”e bas.', 'Bilgisayara göndermek için telefondaki sayfada “Dosya ya da fotoğraf seç”e bas. Gelenler Belgeler, Kanko Desktop içindeki “QR Transfer” klasörüne kaydedilir.', 'İşin bitince “Bitir”e bas. 10 dakika kullanılmazsa kendiliğinden kapanır.'],
    notes: ['QR 30 saniyede bir yenilenir, üstüne basınca hemen değişir. Okutan telefon kod değişse de bağlı kalır.', 'Telefon ve bilgisayar aynı ağda olmalı. Misafir ağı ya da açık bir VPN bağlantıyı engelleyebilir.', 'Dosyalar internete çıkmaz, ama ağ içinde ayrıca şifrelenmez. Müvekkil belgelerini kafe ya da otel ağında aktarma.', 'Tek seferde yüzlerce fotoğraf gönderebilirsin. Aktarım bitene kadar telefonun ekranı açık kalsın. Bağlantı koparsa kalanlar, telefon ağa dönünce sürer.', 'iPhone’da inen dosyalar Dosyalar uygulamasına gider. Bir resmi Fotoğraflar’a almak için “Aç”a bas, sonra resme basılı tut.', 'Adaya ve mini pencereye de eklenebilir.'],
    go: () => ['QR Transfer’i aç', () => open('send')] },
  clip: { name: 'Pano', lead: 'Kopyaladığın yazı, link ve resimleri saklar. Eskisini bulup yeniden kullanırsın.',
    scene: () => h('div', { class: 'sc-clip' }, [['Sayın müvekkil, duruşma günü 14 Ocak', '2 dk'], ['uyap.gov.tr', '9 dk'], ['Saygılarımla, Av. Örnek Örnekoğlu', 'Sabit']].map(([t, w]) => h('div', {}, h('span', {}, t), h('small', {}, w)))),
    steps: ['Önce Pano’yu aç. Sonra her zamanki gibi kopyala, kayıtlar kendiliğinden oluşur.', 'Bir kayda tıkla, sonra istediğin yere Ctrl+V ile yapıştır.', 'Sık kullandığın metinleri “Sabitle”. Sabitlenenler süresi dolunca silinmez.', 'Arama kutusuna birkaç harf yazarak eski bir kaydı bul.'],
    notes: ['Kayıtlar şifrelenir ve yalnızca bu bilgisayarda durur.', 'Parola yöneticilerinin gizli işaretlediği kopyalar kaydedilmez, ama elle kopyaladığın bir parola kaydedilir. Onu “Sil” ile kaldırabilirsin.', 'Hassas bir iş yaparken “Duraklat” düğmesini kullan.', 'Yazılar biçimsiz saklanır: kalın yazı ve renk geri gelmez.'],
    go: () => app.settings.clip ? ['Pano’yu göster', () => open('clip')] : ['Pano’yu aç ve dene', () => { send('set:clip:1'); open('clip'); }] },
  timer: { name: 'Zamanlayıcı', lead: 'Geri sayım yapar, istediğin gün ve saatte hatırlatır.',
    scene: () => sceneValues([['Çay', '4:32'], ['Duruşma', 'Yarın 10.30']]),
    steps: ['Geri sayım için hazır sürelerden birine bas ya da dakikayı yazıp “Başlat”a bas.', 'Hatırlatıcı için ne olduğunu yaz, günü ve saati seç, “Ekle”ye bas. Tekrarlanmasını da seçebilirsin.', 'Ayarlar’daki Bildirimler bölümünden nereden haber vereceğini seç: sağ alt, ada, mini pencere ya da birkaçı.', 'Vakti gelince adada ve mini pencerede “Tamam” diyene kadar durur. “5 dk ertele” ile sonraya bırakabilirsin.', 'Adanın ya da mini pencerenin bir sayfasına “Zamanlayıcı”yı eklersen geri sayımı oradan da başlatırsın.'],
    notes: ['Yalnızca Kanko açıkken çalışır. Pencereyi kapatınca da sürmesi için Ayarlar’dan “Tepside çalış”ı aç.', 'Kanko kapalıyken kaçan hatırlatıcı, açılınca gösterilir. Kaçırmaman gereken süreler için tek başına buna güvenme.', 'Oyun ya da video bir ekranı kaplıyorsa oradaki ada ve mini pencere bitmesini bekler.', 'Hatırlatıcıların şifrelenir ve yalnızca bu bilgisayarda durur. Ada ya da mini pencerede çıkan yazı ekranını paylaşırken görünür.'],
    go: () => ['Zamanlayıcıyı aç', () => open('timer')] },
  notes: { name: 'Notlar', lead: 'Aklındakileri yazar, adadan ve mini pencereden okursun.',
    scene: () => sceneValues([['Duruşma hazırlığı', '3 satır'], ['Alınacaklar', '1 satır']]),
    steps: ['“Yeni not”a basıp yaz. İlk satır notun başlığı olur, yazdıkça kaydedilir.', 'Önemli notu “Sabitle” ile başta tut.', '“Hatırlatıcı kur” notun başlığını Zamanlayıcı’ya taşır, sen günü ve saati seçersin.', 'Adanın ya da mini pencerenin bir sayfasına “Notlar”ı ekle. Nota basınca açılır, “Kopyala” ile yazısını alırsın.'],
    notes: ['Notlar Windows hesabına bağlı şifreyle yalnızca bu bilgisayarda durur. Bilgisayarı sıfırlarsan ya da değiştirirsen geri gelmez.', 'Silinen not geri alınamaz.', 'Adada ya da mini pencerede açık duran not, ekranını paylaşırken görünür.'],
    go: () => ['Notları aç', () => open('notes')] },
  games: { name: 'Oyun', lead: 'Oyundan sonra süre, sıcaklık, güç ve FPS özeti çıkarır.',
    scene: () => sceneValues([['Süre', '1 sa 48 dk'], ['FPS', '231'], ['Ekran kartı', '66°']]),
    steps: ['Oyun raporunu aç. CS2, LoL, World of Tanks, PUBG gibi yaygın oyunlar kendiliğinden tanınır.', 'En az 2 dakika oyna. Oyunu kapatınca rapor Oyun kutusuna gelir.', 'Listede olmayan bir oyunu aynı kutunun altından ekleyebilirsin.', 'FPS görmek için adaya ya da mini pencereye FPS değerini ekle.'],
    notes: ['Oyunlar yalnızca çalışan programların adından tanınır, oyuna dokunulmaz.', 'FPS ölçümü yönetici izni ister.'],
    go: () => app.settings.report ? ['Raporları göster', () => open('game')] : ['Oyun raporunu aç', () => send('set:report:1')], done: () => app.settings.report && 'Oyun raporu açık.' },
  settings: { name: 'Ayarlar ve güncelleme', lead: 'Uygulamanın geneliyle ilgili seçenekler sağ üstteki Ayarlar’dadır. Her aracın kendi ayarı kendi kutusunda durur.',
    scene: () => h('div', { class: 'sc-set' }, [['Tepside çalış', true], ['Windows ile birlikte aç', false]].map(([n, on]) => h('div', {}, h('span', {}, n), h('i', { class: on ? 'on' : null })))),
    steps: ['“Tepside çalış” açıkken pencereyi kapatsan da uygulama saatin yanındaki simgede sürer. Ada, mini pencere ve Pano için bunu açman iyi olur.', 'Tamamen kapatmak için simgeye sağ tıklayıp “Çıkış”ı seç.', '“Görünüm”den uygulamayı koyulaştırabilirsin. “Geceleri koyu” güneş batınca kendiliğinden koyulaştırır.', 'Yeni sürüm çıkınca üstte bir şerit görünür. “İndir ve yeniden başlat”a basman yeterli, ayarların ve kayıtların korunur.', 'Bir seçeneğin yanındaki “?” işareti daha uzun açıklamasını gösterir.'],
    go: () => ['Ayarları aç', () => open('settings')] },
};

function guidePage() {
  const keys = Object.keys(guide), at = keys.indexOf(app.guide), g = guide[app.guide], next = keys[at + 1], [label, act] = g.go(), done = g.done?.();
  const go = k => { app.guide = k; open('guide'); };
  return [h('div', { class: 'guide' },
    h('div', { class: 'toc' }, h('p', {}, 'Nasıl kullanılır?'), keys.map(k => h('button', { id: 'g-' + k, 'aria-current': k === app.guide && 'true', onclick: () => go(k) }, guide[k].name))),
    h('article', {}, h('h2', {}, g.name), h('p', { class: 'lead' }, g.lead), h('div', { class: 'scene', 'aria-hidden': 'true' }, g.scene()),
      h('ol', {}, g.steps.map(t => h('li', {}, t))),
      g.notes ? [h('h3', {}, 'Bilmen iyi olur'), h('ul', {}, g.notes.map(t => h('li', {}, t)))] : null,
      done ? h('p', { class: 'done', role: 'status' }, done) : null,
      h('div', { class: 'actions' }, h('button', { class: 'btn main', id: 'g-try', onclick: act }, label), next ? h('button', { class: 'btn', id: 'g-next', onclick: () => go(next) }, `Sonraki: ${guide[next].name}`) : null)))];
}

const newer = (a, b) => { const x = a.split('.').map(Number), y = b.split('.').map(Number); for (let i = 0; i < 3; i++) if ((x[i] || 0) !== (y[i] || 0)) return (x[i] || 0) > (y[i] || 0); return false; };
/** İlk kurulumda karşılama, güncellemeden sonra yenilikler. again: Ayarlar'dan yeniden açıldı. */
function welcome(again) {
  const el = document.getElementById('welcome'), missed = again ? news.slice(0, 1) : app.first ? [] : news.filter(n => newer(n.version, app.seen));
  if (!app.first && !missed.length) { if (app.seen !== app.version) send('seen'); return; }
  const rest = [document.getElementById('top'), document.querySelector('main')];
  const close = page => { send('seen'); app.first = false; app.seen = app.version; el.hidden = true; rest.forEach(x => { x.inert = false; }); if (page) { app.guide = 'home'; open(page); } };
  const buttons = (first, second) => h('div', { class: 'actions' }, h('button', { class: 'btn main big', id: 'w-first', onclick: first[1] }, first[0]), h('button', { class: 'btn big', id: 'w-second', onclick: second[1] }, second[0]));
  if (app.first && !again) el.replaceChildren(h('div', { class: 'g' }, h('div', { class: 'brand' }, 'Kanko Desktop'), h('h1', { id: 'welcome-title' }, 'Bilgisayarın ve dosyaların tek yerde.'), h('p', { class: 'lead' }, 'Neyin nerede olduğunu kısaca göstereyim. Geçersen sonra sağ üstteki Yardım’dan da bakabilirsin.'),
    buttons(['Nasıl kullanılır?', () => close('guide')], ['Geç', () => close()])));
  else el.replaceChildren(h('div', { class: 'g wide' }, h('div', { class: 'brand' }, `Sürüm ${app.version.split('.').slice(0, 2).join('.')}`), h('h1', { id: 'welcome-title' }, 'Bu sürümde yeni'),
    h('dl', { class: 'news' }, missed.flatMap(n => n.items).map(([k, t]) => [h('dt', {}, k), h('dd', {}, t)]).flat()),
    buttons(['Devam et', () => close()], ['Nasıl kullanılır?', () => close('guide')])));
  el.hidden = false; rest.forEach(x => { x.inert = true; });
  el.focus();
}
