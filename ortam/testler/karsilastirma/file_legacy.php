<?php
// Isolated lab only. No real Moodle container is accepted by the Python caller.
define('CLI_SCRIPT', true);
require('/var/www/html/config.php');
require_once($CFG->libdir.'/filelib.php');
$a=json_decode(stream_get_contents(STDIN),true,512,JSON_THROW_ON_ERROR);
$u=$DB->get_record('user',['username'=>$a['user']??'ogrenci1'],'*',MUST_EXIST);
\core\session\manager::set_user($u);$ctx=context_user::instance($u->id);$fs=get_file_storage();
try {
switch($a['op']) {
case 'prepare':
 update_internal_user_password($u,$u->username);
 $fs->delete_area_files($ctx->id,'user','private');$fs->delete_area_files($ctx->id,'user','draft');
 $repo=$DB->get_field_sql("SELECT ri.id FROM {repository_instances} ri JOIN {repository} r ON r.id=ri.typeid WHERE r.type='upload' ORDER BY ri.id LIMIT 1");
 $out=['user'=>$u->id,'context'=>$ctx->id,'draft'=>file_get_unused_draft_itemid(),'repo'=>(int)$repo,'coursecontext'=>context_course::instance(2)->id];break;
case 'draft':$out=['draft'=>file_get_unused_draft_itemid(),'context'=>$ctx->id];break;
case 'commit':
 file_save_draft_area_files($a['draft'],$ctx->id,'user','private',$a['item']??0,['subdirs'=>true,'maxbytes'=>-1,'maxfiles'=>-1]);
 $out=['files'=>array_values(array_map(fn($f)=>['id'=>$f->get_id(),'name'=>$f->get_filename(),'size'=>$f->get_filesize(),'sha1'=>$f->get_contenthash()],$fs->get_area_files($ctx->id,'user','private',$a['item']??0,'id',false)))];break;
case 'create':
 $f=$fs->create_file_from_string(['contextid'=>$ctx->id,'component'=>'user','filearea'=>$a['area']??'private','itemid'=>$a['item']??0,'filepath'=>$a['path']??'/','filename'=>$a['name'],'userid'=>$u->id],base64_decode($a['data']));$out=['id'=>$f->get_id(),'hash'=>$f->get_contenthash(),'size'=>$f->get_filesize()];break;
case 'inspect':
 $files=$DB->get_records_sql("SELECT id,component,filearea,itemid,filepath,filename,filesize,contenthash,timecreated,timemodified FROM {files} WHERE contextid=? AND component='user' AND filename<>'.' ORDER BY id",[$ctx->id]);
 $out=['files'=>array_values($files),'quota'=>file_get_user_used_space($u->id)];break;
case 'cleardraft':$fs->delete_area_files($ctx->id,'user','draft');$out=['cleared'=>true];break;
case 'trashcleanup':$t=new \core\task\file_trash_cleanup_task();ob_start();$t->execute();ob_end_clean();$out=['ran'=>true];break;
case 'delete':$f=$fs->get_file_by_id($a['id']);$hash=$f->get_contenthash();$f->delete();$out=['deleted'=>true,'filedir'=>file_exists($CFG->dataroot.'/filedir/'.substr($hash,0,2).'/'.substr($hash,2,2).'/'.$hash),'trash'=>file_exists($CFG->dataroot.'/trashdir/'.substr($hash,0,2).'/'.substr($hash,2,2).'/'.$hash)];break;
case 'av': set_config('antiviruses','clamav');foreach(['runningmethod'=>'tcpsocket','tcpsockethost'=>'ceren-file-clam','tcpsocketport'=>3310,'tries'=>1,'clamfailureonupload'=>'tryagain'] as $k=>$v)set_config($k,$v,'antivirus_clamav');$out=['enabled'=>get_config(null,'antiviruses'),'method'=>get_config('antivirus_clamav','runningmethod')];break;
case 'config':foreach($a['values'] as $k=>$v)set_config($k,$v);$out=['configured'=>array_keys($a['values'])];break;
case 'age':$DB->execute("UPDATE {files} SET timecreated=?,timemodified=? WHERE contextid=? AND component='user' AND filearea='draft' AND itemid=?",[time()-($a['created_days']??5)*86400,time()-($a['modified_days']??0)*86400,$ctx->id,$a['draft']]);$out=['aged'=>true];break;
case 'draftstate':
 $out=[];
 foreach ($a['drafts'] as $label=>$id) {
  $rows=$DB->get_records('files',['contextid'=>$ctx->id,'component'=>'user','filearea'=>'draft','itemid'=>(int)$id],
   'id','id,filename,timecreated,timemodified,filesize,contenthash');
  $out[$label]=array_values($rows);
 }
 break;
case 'cleanup':$t=new \core\task\file_temp_cleanup_task();ob_start();$t->execute();ob_end_clean();$out=['ran'=>true];break;
default:throw new Exception('Unknown op');
}
echo "__FILE_LAB_JSON__".json_encode($out,JSON_UNESCAPED_UNICODE|JSON_THROW_ON_ERROR);
} catch(Throwable $e){echo "__FILE_LAB_JSON__".json_encode(['error'=>get_class($e),'message'=>$e->getMessage()]);exit(2);}
