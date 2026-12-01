-- Pop-up promo beranda: bagian baru POPUP di home_contents (gambar 3:4 saja, tidak bisa diklik).
-- Yang tampil di beranda hanya promo aktif dengan urutan paling atas; muncul sekali per sesi.

ALTER TABLE home_contents DROP CONSTRAINT IF EXISTS home_contents_section_check;
ALTER TABLE home_contents ADD CONSTRAINT home_contents_section_check
    CHECK (section IN ('NEWS', 'PRIDE', 'TESTIMONIAL', 'POPUP'));
