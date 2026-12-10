-- Hedef (boş veritabanına aktarım sonrası): ADV tamamlama kayıtlarının bağımsız sayımı ve listesi. Salt okunur.
select 'adv_completed_courses_toplam' as olcu, count(*)::text as deger from adv_completed_courses
union all select 'source_moodleimport', count(*)::text from adv_completed_courses where "Source" = 2 -- CompletionSource.MoodleImport
union all select 'kullanici_eslesmesiz', count(*)::text from adv_completed_courses t where not exists (select 1 from "AspNetUsers" u where u."Id" = t."StudentUserId")
union all select 'ders_eslesmesiz', count(*)::text from adv_completed_courses t where not exists (select 1 from crs_courses c where c."Id" = t."CourseId")
union all select 'icerik_md5', md5(coalesce(string_agg("Id"||':'||"StudentUserId"||':'||"CourseId"||':'||extract(epoch from "CompletedAt")::bigint, '|' order by "Id"), '')) from adv_completed_courses;
select t."Id", t."StudentUserId", u."UserName", t."CourseId", c."ShortName", extract(epoch from t."CompletedAt")::bigint as epoch,
       to_char(t."CompletedAt" at time zone 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS"Z"') as tamamlandi_utc, t."Source"
from adv_completed_courses t join "AspNetUsers" u on u."Id" = t."StudentUserId" join crs_courses c on c."Id" = t."CourseId"
order by t."Id";
