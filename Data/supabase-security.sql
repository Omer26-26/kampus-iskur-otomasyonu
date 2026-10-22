-- Uzak Supabase projesinde yönetici tarafından incelenerek uygulanmalıdır.
-- Bu uygulama kendi ASP.NET oturumlarını kullanır; anon/authenticated rollerine
-- kişisel veri erişimi verilemez. Sunucuda service_role/secret key gerekir.
BEGIN;
ALTER TABLE public.applications ENABLE ROW LEVEL SECURITY;
ALTER TABLE public.application_documents ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS "Herkes basvuru yapabilir" ON public.applications;
DROP POLICY IF EXISTS "Basvurular sorgulanabilir" ON public.applications;
DROP POLICY IF EXISTS "Basvurular guncellenebilir" ON public.applications;
DROP POLICY IF EXISTS "Belge yuklenebilir" ON public.application_documents;
DROP POLICY IF EXISTS "Belgeler okunabilir" ON public.application_documents;
REVOKE ALL ON public.applications, public.application_documents FROM anon, authenticated;
DO $$ BEGIN
  IF to_regclass('public.students') IS NOT NULL THEN
    EXECUTE 'ALTER TABLE public.students ENABLE ROW LEVEL SECURITY';
    EXECUTE 'REVOKE ALL ON public.students FROM anon, authenticated';
  END IF;
  IF to_regclass('public.units') IS NOT NULL THEN
    EXECUTE 'ALTER TABLE public.units ENABLE ROW LEVEL SECURITY';
    EXECUTE 'REVOKE ALL ON public.units FROM anon, authenticated';
  END IF;
END $$;
UPDATE storage.buckets SET public = false WHERE id = 'documents';
DROP POLICY IF EXISTS "Public Access Documents" ON storage.objects;
DROP POLICY IF EXISTS "Public Upload Documents" ON storage.objects;
DROP POLICY IF EXISTS "Public Update Documents" ON storage.objects;
COMMIT;
