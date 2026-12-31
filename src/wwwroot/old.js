// Sayfa çalışmadıysa (çok eski tarayıcı) sessiz kalmak yerine söyler. Bilerek en eski yazımla yazıldı, çeviri dosyasını da kullanmaz.
(function () {
  if (window.kanko) return;
  var en = document.documentElement.lang === 'en', box = document.getElementById('ended');
  document.getElementById('up').style.display = document.getElementById('down').style.display = document.getElementById('bye').style.display = 'none';
  box.removeAttribute('hidden');
  box.innerHTML = en ? '<h2>This browser is too old</h2><p>Update your phone or browser, or open this page in an up-to-date Chrome.</p>'
    : '<h2>Bu tarayıcı çok eski</h2><p>Telefonu ya da tarayıcıyı güncelle veya bu sayfayı güncel bir Chrome’da aç.</p>';
})();
