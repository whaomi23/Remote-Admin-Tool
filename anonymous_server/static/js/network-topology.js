// Network Topology 3D
(function(){
    const container = document.getElementById('topologyContainer');
    if (!container) return;

    let Graph = null;
    let data = { nodes: [], links: [] };

    function buildGraph(clients) {
        const serverId = 'server-root';
        const nodes = [{ id: serverId, name: 'Servidor', type: 'server' }];
        const links = [];
        for (const c of clients) {
            const id = c.guid;
            nodes.push({ id, name: c.hostname || id.substring(0,8), type: 'client', ip: c.ip || '' });
            links.push({ source: serverId, target: id });
        }
        return { nodes, links };
    }

    function colorByType(n){
        return n.type === 'server' ? '#00ff88' : '#00d4ff';
    }

    function init() {
        Graph = ForceGraph3D()(container)
            .width(container.clientWidth)
            .height(container.clientHeight)
            .backgroundColor('#000000')
            .nodeAutoColorBy('type')
            .nodeThreeObject(node => {
                const radius = node.type === 'server' ? 9 : 6; // nodos circulares (esferas)
                const geom = new THREE.SphereGeometry(radius, 24, 24);
                const mat = new THREE.MeshBasicMaterial({ color: colorByType(node) });
                const mesh = new THREE.Mesh(geom, mat);
                return mesh;
            })
            .nodeLabel(node => `${node.name}\n${node.ip ? node.ip+'\n' : ''}${node.id}`)
            .linkColor(() => 'rgba(0,255,136,0.6)')
            .linkOpacity(0.7)
            .linkDirectionalParticles(2)
            .linkDirectionalParticleColor(() => '#00ff88')
            .linkDirectionalParticleSpeed(0.003)
            .onNodeDragEnd(node => { node.fx = node.x; node.fy = node.y; node.fz = node.z; });

        Graph.d3Force('charge').strength(-200);
    }

    async function refresh() {
        try {
            const res = await fetch('/clients');
            const clients = await res.json();
            data = buildGraph(clients);
            Graph && Graph.graphData(data);
        } catch (e) {
            console.error('[Topology] Error fetching clients', e);
        }
    }

    function handleResize(){
        if (!Graph) return;
        Graph.width(container.clientWidth);
        Graph.height(container.clientHeight);
    }

    window.addEventListener('resize', handleResize);

    init();
    refresh();
    setInterval(refresh, 5000);

    window.networkTopology = { refresh };
})();
