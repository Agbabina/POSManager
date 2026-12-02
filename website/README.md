# POSManager product website

React + TypeScript + Vite product and download website for the Windows POSManager application.

## Local development
- npm install
- npm run dev

## Production build
- npm run build
- npm run preview

## Deployment
Configure the Vercel project with the repository root as its root directory. The root vercel.json runs the website build from website/ and publishes website/dist.

Download links point to GitHub Releases. Publish a tagged Windows release and attach the installer/portable ZIP before announcing downloads. The interactive preview uses sample data only; it does not connect to a real store or process payments.