# DarkFogTuner

Dark Fog zorluğunu oyun oynarken, oyunun kendi pencere görünümüyle değiştirir. Panel yalnız oyundayken açılır, Esc menüsünde ve ana menüde kapalıdır. Panelin dili üstteki EN / 中文 / TR düğmeleriyle seçilir. Oyundayken `Ctrl+Shift+K` ile paneli açın, kaydırıcıyı oynatıp fareyi bırakın; ayar o anda uygulanır. Kolay, Normal, Zor ve Aşırı düğmeleri her şeyi birden ayarlar. Kısayol `BepInEx/config/bug.dsp.darkfogtuner.cfg` dosyasındadır.

**Kendi profilleriniz:** bir ad yazıp **Profili kaydet** düğmesine basınca o anki ayarlar saklanır (en çok dört profil). Her profilin düğmesi, ayarları istediğiniz kayıtta ve galakside uygular. Var olan bir adla kaydetmek o profili değiştirir; **Profili sil** kutudaki adı taşıyan profili siler. Tehdit seviyesi tek seferlik bir işlem olduğu için profile girmez.

Her kaydırıcıda Normal değerini gösteren bir işaret vardır. Çubuk bu işaretten başlar: turuncu Normal'den zor, mavi Normal'den kolay demektir. Normal'deki değerler soluk görünür, üzerinde olduğunuz ön ayarın düğmesi vurgulanır.

Kaydırıcıların altındaki turuncu ipuçları, siz sürüklerken ayarların birbirinden ne beklediğini söyler; örneğin daha çok gezegen üssü inişi için yayılma ve inşa hızının da artması gerektiğini.

[English documentation](https://github.com/darkenb/DarkFogTuner/blob/main/README.md)

| Ayar | Aralık | Ne yapar |
|---|---|---|
| Saldırganlık | Uysal - Çılgın | Oyunun altı kademesi |
| Saldırı sıklığı | ×0,1 - ×100 | Kovan ve gezegen üslerinde saldırı için gereken tehdit |
| Filo büyüklüğü | ×0,1 - ×20 | Saldırı başına birim sayısı |
| Dalga başına filo artışı | 0 - ×10 | Saldırıların dalga dalga büyüme hızı; 0 büyümeyi durdurur |
| Diğer yıldızlara yayılma | 0 - ×20 | Tohumların fırlatılma olasılığı; 0 yeni fırlatmaları durdurur |
| Gezegen üssü inişi | 0 - ×20 | Kovanların kendi yıldızındaki gezegenlere üs kurmak için relay gönderme sıklığı; 0 yeni inişleri durdurur |
| Gezegen başına üs | ×1 - ×5 | Bir kovanın her gezegende aynı anda bulundurabileceği relay sayısı (oyun 7 izin verir, çok kovanlı yıldızlarda daha az) |
| İnşa ve üretim hızı | ×0,1 - ×10 | Kovan ve üs inşası, birim üretimi |
| Enerji tehdidi, savaş tehdidi | ×0,01 - ×100 | Oyunun tehdit çarpanları. Enerji tehdidi yalnız gezegen üslerini besler; Dyson küresinin uzay tehdidi saldırı sıklığına bağlıdır |
| Savaş deneyimi | ×0,01 - ×20 | Oyunun deneyim çarpanı |
| Birim kapasitesi | ×1 - ×20 | Kovan veya üssün tutabileceği birim sayısı. Uzay saldırısı tavanını da 1440'a kadar yükseltir |
| Bedava birim üretimi | ×1 - ×50 | Tik başına ek üretim turu; kovandan madde veya enerji harcamaz |
| Düşman hasarı | ×0,1 - ×100 | Binalara, dron/filolara, mekaya, kişisel enerji kalkanına ve gezegen kalkanlarına verilen hasar |
| Düşman dayanıklılığı | ×0,1 - ×100 | Karanlık Sis birim ve yapılarının zırh sonrası aldığı hasarı böler (düşman EXP'sini bozmaz). 30. seviyenin üstüne eklenir |
| Yeni kovan seviyesi | 0 - 30 | Yalnız bundan sonra kurulan kovanların başlangıç seviyesi |
| Yeni kovan başlangıç gelişimi | 0 - 4 | Vanilla galaksi üretim ayarı (oyun içi yeni kurulan kovanlar tarafından okunmaz) |
| Tehdit seviyesi | %0 - %100 | Kaydırıcıyı bıraktığınızda bütün kovanların ve gezegen üslerinin saldırı göstergesini bir kez bu değere getirir; %100 saldırıları başlatır. En yüksek göstergeyi gösterir. Saklanmaz; Pasif ve altı seviyeler yine saldırmaz |

Oyunun kendi ayarları kayıt dosyasında saklanır. Saldırı sıklığı, filo büyüklüğü, filo artışı, yayılma, gezegen üssü inişi ve gezegen başı sınırı, birim kapasitesi, üretim, düşman hasarı ve dayanıklılığı ise config dosyasında galaksi başına saklanır; aynı galaksinin kayıtları bu değerleri paylaşır.

## They Come From Void (DSP_Battle)

Bu modla birlikte yükleme, kaydetme ve uzay saldırıları sorunsuz çalışır. İki mod aynı hasar metotlarını yamaladığı için etkileri beklenmedik şekilde birleşebilir; örneğin kalıntı hasar bonusları veya kalkanlar farklı davranabilir. Böyle bir şey görürseniz ikisini ×1'e alıp [bildirin](https://github.com/darkenb/DarkFogTuner/issues).

## Sınırlar

- Kovan sayısı ve başlangıçtaki kovanlar yeni oyun ayarlarından üretilir, sonradan değişmez; bunlar için yeni oyun ekranında UniverseGenTweaks kullanın.
- Saldırı yalnız var olan birimleri kullanabilir; filo büyüklüğünün görünmesi için kapasite ve üretim de gerekir. Uzay saldırısı kovan başına 1440, yer saldırısı üs başına 180 birimde durur (oyunun birim yuvaları).
- Çok yüksek kapasite ve üretim kare hızını düşürebilir.
- Gezegen üsleri yalnız aynı yıldız sistemindeki kovanlardan gelir. Kovanı olmayan sistemlerin gezegenleri, oraya bir tohum kovan kurana kadar boş kalır; bu yüzden yayılmayı da artırın. Galactic Scale'in çok sayıda yıldızında sistemlerin çoğu kovansız başlar.
- İniş için boşta relay gerekir: kovan bunları inşa hızıyla üretir, çok yüksek iniş değerlerinde relay tükenir.
- Zorluğu düşürmek oyunun kendi değişikliği gibi kaydedilir, yani meta veri ulaşılan en düşük değere göre hesaplanır. Oyunun kendi değişikliğinden farklı olarak meta veri bedeli alınmaz.
- `gameDesc.combatSettings` değiştirilmez (kayıt seed anahtarı ve meta veri küme kimliği korunur). Çok oyunculu için yapılmadı. Mod kaldırılırsa kayıttaki oyun ayarları kalır; saldırı eşikleri her kovanın bir sonraki saldırısından sonra normale döner.
