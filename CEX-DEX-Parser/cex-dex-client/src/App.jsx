import { useState } from 'react';
import Welcome from './components/Welcome';
import DashboardView from './components/DashboardView';
import './App.css';

export default function App() {
  const [view, setView] = useState('welcome');

  return (
    <div className="app-shell">
      {view === 'welcome'
        ? <Welcome onEnter={() => setView('dashboard')} />
        : <DashboardView onHome={() => setView('welcome')} />}
    </div>
  );
}
