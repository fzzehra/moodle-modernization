<?php
// Only in the disposable comparison container. Never use a production DB.
define('CLI_SCRIPT', true);
if (getenv('K2_LAB') !== 'isolated') exit(2);
require('/var/www/html/config.php');
require_once($CFG->libdir . '/filelib.php');
require_once($CFG->libdir . '/filestorage/file_system.php');
require_once($CFG->libdir . '/filestorage/file_system_filedir.php');

class K2Filedir extends file_system_filedir {
    public static $between;
    public function is_file_readable_remotely_by_hash($contenthash) {
        $hook = self::$between;
        if ($hook) {
            self::$between = null;
            $hook($contenthash);
        }
        return parent::is_file_readable_remotely_by_hash($contenthash);
    }
}

$base = sys_get_temp_dir() . '/k2-' . bin2hex(random_bytes(10));
if (!mkdir($base, 0700)) exit(3);
$CFG->filedir = $base . '/files';
$CFG->trashdir = $base . '/trash';
$CFG->alternative_file_system_class = K2Filedir::class;
$fs = get_file_storage();
if (!($fs->get_file_system() instanceof K2Filedir)) exit(4);
$user = $DB->get_record('user', ['username'=>'ogrenci1'], '*', MUST_EXIST);
\core\session\manager::set_user($user);
$ctx = context_user::instance($user->id);
$tx = $DB->start_delegated_transaction();
function create_sample($name, $text) {
    global $ctx, $user, $fs;
    return $fs->create_file_from_string(['contextid'=>$ctx->id,'component'=>'user',
        'filearea'=>'draft','itemid'=>file_get_unused_draft_itemid(),'filepath'=>'/',
        'filename'=>$name,'userid'=>$user->id], $text);
}
function state_of_sample($hash) {
    global $DB,$CFG;
    clearstatcache();
    $suffix = '/'.substr($hash,0,2).'/'.substr($hash,2,2).'/'.$hash;
    return ['references'=>$DB->count_records('files',['contenthash'=>$hash]),
        'live'=>is_file($CFG->filedir.$suffix), 'trash'=>is_file($CFG->trashdir.$suffix)];
}
$proof = [];
try {
    $fresh = create_sample('fresh.txt', bin2hex(random_bytes(32)));
    $h = $fresh->get_contenthash();
    $fresh->delete();
    $proof['03']['before'] = state_of_sample($h);
    $start = microtime(true);
    $fs->get_file_system()->cron();
    $proof['03']['after'] = state_of_sample($h);
    $proof['03']['cleanup_ms'] = round(1000*(microtime(true)-$start),2);
    $text = bin2hex(random_bytes(32));
    $one = create_sample('first.txt', $text);
    $h = $one->get_contenthash();
    K2Filedir::$between = function($hash) use ($h, $text, &$proof) {
        if ($hash !== $h) throw new Exception('Unexpected content');
        $proof['04']['before_reuse'] = state_of_sample($hash);
        create_sample('again.txt', $text);
        $proof['04']['after_reuse'] = state_of_sample($hash);
    };
    $one->delete();
    $proof['04']['after_delete'] = state_of_sample($h);
    $fs->get_file_system()->cron();
    $proof['04']['after_cleanup'] = state_of_sample($h);
} finally {
    $rollback = new Exception('test rollback');
    try { $tx->rollback($rollback); }
    catch (Exception $e) { if ($e !== $rollback) throw $e; }
}
echo json_encode($proof, JSON_PRETTY_PRINT) . PHP_EOL;
