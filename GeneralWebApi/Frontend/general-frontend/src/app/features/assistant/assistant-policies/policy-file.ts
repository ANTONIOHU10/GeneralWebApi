// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-policies/policy-file.ts
import { SavePolicy } from 'app/contracts/policies/policy.model';

/**
 * What a text or Markdown file says about a policy. It can begin with
 * "title", "access" and "validUntil" between two lines of ---. Without a known
 * access there is none in the result, so that nothing is shown to everybody by mistake.
 */
export function readPolicyFile(
  name: string,
  content: string
): Partial<SavePolicy> {
  const [, header, rest] =
    /^\uFEFF?---\r?\n([\s\S]*?)\r?\n---\r?\n([\s\S]*)$/.exec(content) ?? [];
  const values = new Map(
    (header ?? '')
      .split(/\r?\n/)
      .map(line => /^(\w+):\s*(.+?)\s*$/.exec(line))
      .filter(match => match !== null)
      .map(([, key, value]) => [key, value])
  );
  const access = values.get('access');
  const validUntil = values.get('validUntil');
  return {
    title: values.get('title') ?? name.replace(/\.\w+$/, ''),
    text: (rest ?? content).replace(/^\uFEFF/, '').trim(),
    validUntil: /^\d{4}-\d{2}-\d{2}$/.test(validUntil ?? '')
      ? validUntil
      : null,
    ...(access === 'all' || access === 'manager' ? { access } : {}),
  };
}
