// Claude Code Stop hook. While a /start-task run of this session has open work, exit code 2 sends the agent back to it with
// the next step. A run ends when it is finished, when every task left waits for the developer's answer, or when the
// developer says stop (npm run task:record). See .claude/settings.json and scripts/start-task/record.mjs.
import { readFileSync } from 'node:fs';
import { findOpenWork, readRecord, writeRecord } from '../start-task/record.mjs';

const input = JSON.parse(readFileSync(0, 'utf8'));
const record = readRecord();

if (record?.status !== 'running') {
  process.exit(0);
}
if (!record.session) {
  // The shell did not know its session, so the run belongs to the first one that tries to stop.
  record.session = input.session_id;
  writeRecord(record);
}
// A task in the background wakes the agent when it ends, so the run may wait for one that is sure to end: an agent, a watched
// check or a playtest. A server somebody left running would never wake it.
const endingCommand =
  /\bgh (pr checks|run watch)\b|\bnpm run (--silent )?(check|format|playtest|task:record|unity:|load-test:steps)|run-playtest\.mjs|build-players\.mjs|run-record\.mjs/;
const isAwaited = ({ type, command }) => type === 'subagent' || type === 'workflow' || (type === 'shell' && endingCommand.test(command ?? ''));
// Another session's run is not this one's to finish.
if (record.session !== input.session_id || (input.background_tasks ?? []).some(isAwaited)) {
  process.exit(0);
}

const open = findOpenWork(record);
if (open.length > 0) {
  process.stderr.write(
    `The run of ${record.goal} has open work, so go on with it:\n\n${open.join('\n')}\n\n` +
      'A task that needs a decision only the developer can make is parked: npm run task:record -- park <task> --question "...". ' +
      'When the developer has said to stop: npm run task:record -- stop --said "<their words>".\n'
  );
  process.exit(2);
}

process.exit(0);
