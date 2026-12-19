/**
 * O som do aviso de nova cobrança (27/10/2026): duas notas curtas, geradas pelo navegador (sem arquivo de áudio).
 * O navegador só toca som depois de um clique ou tecla na página; antes disso, o aviso aparece sem som.
 */
let audio: AudioContext | undefined;

/** Liga o áudio no primeiro clique ou tecla (a regra de "tocar sozinho" dos navegadores). */
export function prepararSom() {
  const ligar = () => {
    audio ??= new AudioContext();
    void audio.resume();
  };
  window.addEventListener('pointerdown', ligar, { once: true });
  window.addEventListener('keydown', ligar, { once: true });
}

export function tocarAvisoDeCobranca() {
  if (!audio || audio.state !== 'running') {
    return;
  }

  const inicio = audio.currentTime;
  [880, 1320].forEach((frequencia, i) => {
    const nota = audio!.createOscillator();
    const volume = audio!.createGain();
    nota.frequency.value = frequencia;
    volume.gain.setValueAtTime(0.0001, inicio + i * 0.16);
    volume.gain.exponentialRampToValueAtTime(0.18, inicio + i * 0.16 + 0.02);
    volume.gain.exponentialRampToValueAtTime(0.0001, inicio + i * 0.16 + 0.3);
    nota.connect(volume).connect(audio!.destination);
    nota.start(inicio + i * 0.16);
    nota.stop(inicio + i * 0.16 + 0.32);
  });
}
