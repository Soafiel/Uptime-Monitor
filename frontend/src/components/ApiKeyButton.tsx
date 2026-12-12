import { useState } from 'react';
import { getApiKey, setApiKey } from '../api';

export default function ApiKeyButton() {
  const [hasKey, setHasKey] = useState(getApiKey() !== '');

  const edit = () => {
    const value = window.prompt(
      'Klucz API (zapisze się tylko w tej przeglądarce). Pusta wartość usuwa klucz.',
      getApiKey()
    );
    if (value === null) return;
    const key = value.trim();
    setApiKey(key);
    setHasKey(key !== '');
  };

  return (
    <button className="btn" onClick={edit}>
      {hasKey ? '🔑 Klucz API ustawiony' : '🔒 Ustaw klucz API'}
    </button>
  );
}
