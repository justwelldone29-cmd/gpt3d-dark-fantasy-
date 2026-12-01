import { useState, type CSSProperties } from "react";
import { Plus } from "lucide-react";
import type { Game } from "../types";
import { ArtImg, GameIcon, hasArt } from "./GameArt";

interface Props {
  games: Game[];
  recent: string[];
  query: string;
  demo: boolean;
  onSelect: (id: string) => void;
  onAddGame: () => void;
}

export function Home({ games, recent, query, demo, onSelect, onAddGame }: Props) {
  const byId = new Map(games.map((g) => [g.id, g]));
  const ordered = [
    ...games.filter((g) => g.running),
    ...games.filter((g) => g.favorite),
    ...recent.map((id) => byId.get(id)).filter((g): g is Game => !!g),
    ...games.filter((g) => g.installed),
    ...games.filter((g) => g.steam_app), // then games we have artwork for
    ...games,
  ];
  const search = query.trim().toLocaleLowerCase();
  const picks = [...new Map(ordered.map((g) => [g.id, g])).values()]
    .filter((g) => g.name.toLocaleLowerCase().includes(search));

  return (
    <div className="home">
      <div className="home-head">
        <h1>Игры</h1>
        {!demo && <button className="btn btn-ghost" onClick={onAddGame}><Plus size={16} /> Добавить игру</button>}
      </div>
      {picks.length === 0 && <p className="muted" role="status">{search ? "Игры не найдены." : "Каталог пока пуст."}</p>}
      <div className="covers">
        {picks.map((g) => (
          <Cover key={g.id} game={g} onClick={() => onSelect(g.id)} />
        ))}
      </div>
    </div>
  );
}

function Cover({ game, onClick }: { game: Game; onClick: () => void }) {
  const [art, setArt] = useState(() => hasArt(game.id, "cover"));
  const status = game.running ? "Запущена" : game.installed ? "Установлена" : game.genre;
  return (
    <button className="cover" onClick={onClick} style={{ "--game": game.color } as CSSProperties}>
      <span className={`cover-art ${art ? "" : "cover-plain"}`}>
        {art ? (
          <ArtImg id={game.id} kind="cover" onMissing={() => setArt(false)} />
        ) : (
          <>
            <GameIcon game={game} size={56} />
          </>
        )}
        {game.running && <span className="cover-live" aria-hidden="true" />}
      </span>
      <span className="cover-name">{game.name}</span>
      <span className="cover-sub">{status}</span>
    </button>
  );
}
