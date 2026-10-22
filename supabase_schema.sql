-- ==============================================================================
-- İŞKUR GENÇLİK PROGRAMI BAŞVURU OTOMASYONU - SUPABASE VERİTABANI VE STORAGE ŞEMASI
-- ==============================================================================
-- Bu betiği Supabase Dashboard > SQL Editor sekmesinde çalıştırabilirsiniz.

-- 1. BAŞVURULAR TABLOSU (applications)
create table if not exists public.applications (
    id uuid primary key default gen_random_uuid(),
    created_at timestamp with time zone default timezone('utc'::text, now()) not null,
    updated_at timestamp with time zone default timezone('utc'::text, now()) not null,
    
    -- Öğrenci Bilgileri
    tc_no varchar(11) not null,
    first_name varchar(100) not null,
    last_name varchar(100) not null,
    phone varchar(20) not null,
    email varchar(150) not null,
    student_no varchar(30) not null,
    faculty varchar(150) not null,
    department varchar(150) not null,
    iban varchar(34) not null,
    
    -- Başvuru Türü: 'YURTTA_KALAN' veya 'YURTTA_KALMAYAN'
    application_type varchar(50) not null,
    
    -- Başvuru Durumu: 'BEKLEMEDE', 'ONAYLANDI', 'REDDEDILDI', 'EKSIK_BELGE'
    status varchar(30) default 'BEKLEMEDE' not null,
    
    -- Takip Kodu (Öğrencinin durum sorgulaması için)
    tracking_code varchar(30) not null unique,
    
    -- İnceleme Notları (Yönetici/Okul Yetkilisi Notu)
    admin_notes text
);

-- 2. BAŞVURU BELGELERİ TABLOSU (application_documents)
create table if not exists public.application_documents (
    id uuid primary key default gen_random_uuid(),
    application_id uuid references public.applications(id) on delete cascade not null,
    document_category varchar(100) not null,
    document_name varchar(255) not null,
    file_name varchar(255) not null,
    file_path text not null,
    file_size bigint default 0,
    content_type varchar(100),
    created_at timestamp with time zone default timezone('utc'::text, now()) not null
);

-- 3. İNDEKS TANIMLAMALARI
create index if not exists idx_applications_tc on public.applications(tc_no);
create index if not exists idx_applications_tracking on public.applications(tracking_code);
create index if not exists idx_applications_status on public.applications(status);
create index if not exists idx_app_docs_app_id on public.application_documents(application_id);

-- 4. OTOMATİK GÜNCELLENME TRIGGER'I
create or replace function update_updated_at_column()
returns trigger as $$
begin
    new.updated_at = timezone('utc'::text, now());
    return new;
end;
$$ language plpgsql;

drop trigger if exists tr_applications_updated_at on public.applications;
create trigger tr_applications_updated_at
    before update on public.applications
    for each row
    execute function update_updated_at_column();

-- 5. RLS (ROW LEVEL SECURITY) POLİTİKALARI
-- Tablolarda güvenliği açıyoruz
alter table public.applications enable row level security;
alter table public.application_documents enable row level security;

-- Anonim/Öğrenci başvuru yapabilmesi için INSERT yetkisi
create policy "Herkes basvuru yapabilir"
    on public.applications for insert
    with check (false);

-- Öğrencinin kendi başvurusunu sorgulayabilmesi ve admin incelemesi için SELECT yetkisi
create policy "Basvurular sorgulanabilir"
    on public.applications for select
    using (false);

-- Güncelleme yetkisi (Durum değiştirme veya admin notu)
create policy "Basvurular guncellenebilir"
    on public.applications for update
    using (false);

-- Belgeler için politikalar
create policy "Belge yuklenebilir"
    on public.application_documents for insert
    with check (false);

create policy "Belgeler okunabilir"
    on public.application_documents for select
    using (false);

-- 6. STORAGE BUCKET TANIMI ('documents')
-- Supabase Storage içinde belgelerin tutulacağı 'documents' bucket'ını oluşturur:
insert into storage.buckets (id, name, public)
values ('documents', 'documents', false)
on conflict (id) do update set public = false;

-- Storage için okuma ve yazma politikaları:
create policy "Public Access Documents"
on storage.objects for select
using (false);

create policy "Public Upload Documents"
on storage.objects for insert
with check (false);

create policy "Public Update Documents"
on storage.objects for update
using (false);
