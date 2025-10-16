// Control Master - CRM Dashboard
class ControlMaster {
    constructor(socket) {
        this.socket = socket;
        this.currentClientGuid = null;
        this.clients = [];
        this.clientGuids = []; // Array para almacenar GUIDs de clientes conectados
        this.commandHistory = [];
        this.activityFeed = [];
        this.lastClientCount = -1; // Para evitar spam de mensajes
        this.stats = {
            commandsSent: 0,
            successRate: 98.5,
            avgResponseTime: 245,
            activeClients: 0
        };
        this.init();
    }

    init() {
        console.log('[ControlMaster] Inicializando Control Master Dashboard...');
        this.setupEventListeners();
        this.setupCommandButtons();
        this.setupClientSelector();
        this.setupQuickActions();
        this.setupActivityFeed();
        this.setupCommandLog();
        this.setupDiskInfo();
        
        // Verificar conexión al servidor
        this.checkServerConnection().then(() => {
        this.refreshClients();
            this.updateStats();
            this.addActivityFeed('system', 'Control Master Dashboard iniciado');
            
            // Configurar intervalos
        setInterval(() => this.refreshClients(), 5000);
            setInterval(() => this.updateStats(), 2000);
        }).catch((error) => {
            console.error('[ControlMaster] Error de conexión:', error);
            this.addActivityFeed('error', 'Error de conexión con el servidor');
        });
    }

    async checkServerConnection() {
        try {
            console.log('[ControlMaster] Verificando conexión con el servidor...');
            this.updateConnectionStatus('checking', 'Verificando conexión...');
            
            const response = await fetch('/clients', { 
                method: 'HEAD',
                timeout: 5000 
            });
            
            if (response.ok) {
                console.log('[ControlMaster] Conexión con servidor OK');
                this.updateConnectionStatus('connected', 'Conectado');
                return true;
            } else {
                throw new Error(`Servidor respondió con ${response.status}`);
            }
        } catch (error) {
            console.error('[ControlMaster] Error de conexión:', error);
            this.updateConnectionStatus('error', 'Error de conexión');
            throw error;
        }
    }

    updateConnectionStatus(status, message) {
        const indicator = document.getElementById('connection-status');
        if (!indicator) return;

        // Remover clases anteriores
        indicator.classList.remove('connected', 'error');
        
        // Agregar nueva clase
        if (status === 'connected') {
            indicator.classList.add('connected');
        } else if (status === 'error') {
            indicator.classList.add('error');
        }
        
        // Actualizar mensaje
        const icon = indicator.querySelector('i');
        if (icon) {
            if (status === 'connected') {
                icon.className = 'fas fa-circle';
            } else if (status === 'error') {
                icon.className = 'fas fa-exclamation-circle';
            } else {
                icon.className = 'fas fa-spinner fa-spin';
            }
        }
        
        indicator.innerHTML = `${icon.outerHTML} ${message}`;
    }

    setupEventListeners() {
        // Escuchar cuando se selecciona un cliente desde el modal
        document.addEventListener('clientSelected', (event) => {
            this.currentClientGuid = event.detail.guid;
            this.syncSelectorWithGuid();
            this.updateControlStatus();
        });

        // Escuchar cuando se cierra el modal
        document.addEventListener('modalClosed', () => {
            // no forzar limpiar selección si ya se eligió en selector
            this.updateControlStatus();
        });
    }

    setupClientSelector() {
        const sel = document.getElementById('client-select');
        const refreshBtn = document.getElementById('refresh-clients-btn');
        const testGuidsBtn = document.getElementById('test-guids-btn');
        
        if (sel) {
            sel.addEventListener('change', () => {
                const guid = sel.value || '';
                if (guid) {
                    this.currentClientGuid = guid;
                    this.updateControlStatus();
                    this.addActivityFeed('connection', `Cliente seleccionado: ${guid.substring(0, 8)}...`);
                } else {
                    this.currentClientGuid = null;
                    this.updateControlStatus();
                }
            });
        }
        
        if (refreshBtn) {
            refreshBtn.addEventListener('click', () => {
                this.refreshClients();
                this.addActivityFeed('system', 'Lista de clientes actualizada');
            });
        }
        
        if (testGuidsBtn) {
            testGuidsBtn.addEventListener('click', () => {
                this.testAllGuids();
            });
        }
    }

    setupQuickActions() {
        const connectBtn = document.getElementById('quick-connect-btn');
        const monitorBtn = document.getElementById('quick-monitor-btn');
        
        if (connectBtn) {
            connectBtn.addEventListener('click', () => {
                if (this.currentClientGuid) {
                    this.openClientViewer();
                }
            });
        }
        
        if (monitorBtn) {
            monitorBtn.addEventListener('click', () => {
                if (this.currentClientGuid) {
                    this.openClientMonitor();
                }
            });
        }
    }

    setupActivityFeed() {
        const feedToggles = document.querySelectorAll('.crm-feed-toggle');
        feedToggles.forEach(toggle => {
            toggle.addEventListener('click', () => {
                feedToggles.forEach(t => t.classList.remove('active'));
                toggle.classList.add('active');
                this.filterActivityFeed(toggle.dataset.filter);
            });
        });
    }

    setupCommandLog() {
        const clearBtn = document.getElementById('clear-log-btn');
        const exportBtn = document.getElementById('export-log-btn');
        
        if (clearBtn) {
            clearBtn.addEventListener('click', () => {
                this.clearCommandLog();
            });
        }
        
        if (exportBtn) {
            exportBtn.addEventListener('click', () => {
                this.exportCommandLog();
            });
        }
    }

    async refreshClients() {
        try {
            console.log('[ControlMaster] Refrescando clientes...');
            this.updateConnectionStatus('checking', 'Actualizando...');
            
            // Obtener clientes normales
            const res = await fetch('/clients');
            console.log('[ControlMaster] Respuesta fetch:', res.status, res.statusText);
            
            if (!res.ok) {
                throw new Error(`HTTP ${res.status}: ${res.statusText}`);
            }
            
            const items = await res.json();
            console.log('[ControlMaster] Respuesta del servidor:', items);
            console.log('[ControlMaster] Tipo de respuesta:', typeof items, Array.isArray(items));
            
            this.clients = Array.isArray(items) ? items : [];
            console.log('[ControlMaster] Clientes procesados:', this.clients.length, this.clients);
            
            // Debug adicional
            if (this.clients.length === 0) {
                console.warn('[ControlMaster] ⚠️ No se encontraron clientes activos');
                console.log('[ControlMaster] Verificando si hay clientes en el servidor...');
                
                // Verificar directamente el endpoint
                const debugRes = await fetch('/clients');
                const debugItems = await debugRes.json();
                console.log('[ControlMaster] Debug - Todos los clientes:', debugItems);
            }
            
            // Obtener GUIDs de clientes conectados
            await this.refreshClientGuids();
            
            this.populateClientSelector();
            this.populateDiskClientSelector();
            this.updateClientStats();
            
            // Actualizar estado de conexión
            this.updateConnectionStatus('connected', `Conectado (${this.clients.length} clientes)`);
            
            // Log para debug (solo si cambió el número de clientes)
            const currentCount = this.clients.length;
            if (currentCount !== this.lastClientCount) {
                this.lastClientCount = currentCount;
                if (currentCount > 0) {
                    this.addActivityFeed('connection', `${currentCount} cliente(s) encontrado(s)`);
                } else {
                    this.addActivityFeed('warning', 'No se encontraron clientes conectados');
                }
            }
            
        } catch (e) {
            console.error('[ControlMaster] Error cargando clientes:', e);
            this.updateConnectionStatus('error', 'Error de conexión');
            this.addActivityFeed('error', `Error al cargar clientes: ${e.message}`);
            
            // Mostrar error en el selector
            const sel = document.getElementById('client-select');
            if (sel) {
                sel.innerHTML = '<option value="">❌ Error cargando clientes</option>';
            }
        }
    }

    async refreshClientGuids() {
        try {
            console.log('[ControlMaster] Obteniendo GUIDs de clientes conectados...');
            
            const res = await fetch('/api/clients/guids');
            
            if (!res.ok) {
                console.warn('[ControlMaster] No se pudieron obtener los GUIDs:', res.status);
                return;
            }
            
            const guids = await res.json();
            console.log('[ControlMaster] GUIDs obtenidos:', guids);
            
            const newGuids = Array.isArray(guids) ? guids : [];
            
            // Solo actualizar si cambió el número de GUIDs
            if (newGuids.length !== this.clientGuids.length) {
                this.clientGuids = newGuids;
                
                // Log de GUIDs activos
                const activeGuids = this.clientGuids.filter(g => g.status === 'active');
                console.log('[ControlMaster] GUIDs activos:', activeGuids.length, activeGuids.map(g => g.guid));
                
                if (this.clientGuids.length > 0) {
                    this.addActivityFeed('system', `${this.clientGuids.length} GUID(s) de clientes conectados obtenidos`);
                    
                    // Mostrar detalles de los GUIDs
                    const activeGuids = this.clientGuids.filter(g => g.status === 'active');
                    const inactiveGuids = this.clientGuids.filter(g => g.status === 'inactive');
                    
                    if (activeGuids.length > 0) {
                        this.addActivityFeed('connection', `${activeGuids.length} GUID(s) activo(s): ${activeGuids.map(g => g.guid.substring(0, 8) + '...').join(', ')}`);
                    }
                    
                    if (inactiveGuids.length > 0) {
                        this.addActivityFeed('warning', `${inactiveGuids.length} GUID(s) inactivo(s): ${inactiveGuids.map(g => g.guid.substring(0, 8) + '...').join(', ')}`);
                    }
                }
            } else {
                // Actualizar la referencia sin agregar mensajes
                this.clientGuids = newGuids;
            }
            
        } catch (e) {
            console.error('[ControlMaster] Error obteniendo GUIDs:', e);
            this.addActivityFeed('error', `Error obteniendo GUIDs: ${e.message}`);
        }
    }

    updateClientStats() {
        const activeClients = this.clients.filter(c => {
            const age = c.age_seconds;
            return age !== null && age < 10;
        }).length;
        
        this.stats.activeClients = activeClients;
        document.getElementById('activeClientsCount').textContent = activeClients;
    }

    updateStats() {
        // Update command stats
        document.getElementById('commandsSentCount').textContent = this.stats.commandsSent;
        document.getElementById('successRate').textContent = this.stats.successRate + '%';
        document.getElementById('avgResponseTime').textContent = this.stats.avgResponseTime + 'ms';
        
        // Update progress bars
        this.updateProgressBars();
    }

    updateProgressBars() {
        const clientsProgress = document.getElementById('clientsProgress');
        const commandsProgress = document.getElementById('commandsProgress');
        const successProgress = document.getElementById('successProgress');
        const responseProgress = document.getElementById('responseProgress');

        if (clientsProgress) {
            const activeClients = this.stats.activeClients;
            const maxClients = 10;
            const percentage = Math.min((activeClients / maxClients) * 100, 100);
            clientsProgress.style.width = percentage + '%';
        }

        if (commandsProgress) {
            const commandsSent = this.stats.commandsSent;
            const maxCommands = 100;
            const percentage = Math.min((commandsSent / maxCommands) * 100, 100);
            commandsProgress.style.width = percentage + '%';
        }

        if (successProgress) {
            successProgress.style.width = this.stats.successRate + '%';
        }

        if (responseProgress) {
            const percentage = Math.max(100 - (this.stats.avgResponseTime / 5), 0);
            responseProgress.style.width = percentage + '%';
        }
    }

    populateClientSelector() {
        const sel = document.getElementById('client-select');
        if (!sel) {
            console.error('[ControlMaster] Selector de clientes no encontrado');
            return;
        }
        
        console.log('[ControlMaster] Poblando selector con', this.clients.length, 'clientes');
        console.log('[ControlMaster] GUIDs disponibles:', this.clientGuids.length, this.clientGuids.map(g => g.guid));
        
        const prev = sel.value;
        sel.innerHTML = '';
        
        // Opción por defecto
        const opt0 = document.createElement('option');
        opt0.value = '';
        const totalClients = this.clients.length;
        const totalGuids = this.clientGuids.length;
        opt0.textContent = totalClients === 0 ? '— No hay clientes conectados —' : `— Selecciona un cliente (${totalClients} clientes, ${totalGuids} GUIDs) —`;
        sel.appendChild(opt0);
        
        // Agregar clientes con información de GUIDs
        for (const c of this.clients) {
            if (!c.guid) {
                console.warn('[ControlMaster] Cliente sin GUID:', c);
                continue;
            }
            
            const hostname = c.hostname || 'Sin nombre';
            const guid = c.guid.substring(0, 8) + '...';
            const ip = c.ip ? ` • ${c.ip}` : '';
            const status = c.age_seconds !== null && c.age_seconds < 10 ? '🟢' : '🔴';
            
            // Verificar si el GUID está en la lista de GUIDs conectados
            const guidInfo = this.clientGuids.find(g => g.guid === c.guid);
            const guidStatus = guidInfo ? (guidInfo.status === 'active' ? '🟢' : '🟡') : '🔴';
            const guidLabel = guidInfo ? ` [GUID: ${guidStatus}]` : ' [GUID: No disponible]';
            
            const label = `${status} ${hostname} • ${guid}${ip}${guidLabel}`;
            const opt = document.createElement('option');
            opt.value = c.guid;
            opt.textContent = label;
            sel.appendChild(opt);
        }
        
        // Agregar separador si hay GUIDs adicionales
        if (this.clientGuids.length > this.clients.length) {
            const separator = document.createElement('option');
            separator.disabled = true;
            separator.textContent = '— GUIDs adicionales —';
            sel.appendChild(separator);
            
            // Agregar GUIDs que no están en la lista de clientes
            for (const guidInfo of this.clientGuids) {
                if (!this.clients.some(c => c.guid === guidInfo.guid)) {
                    const guid = guidInfo.guid.substring(0, 8) + '...';
                    const status = guidInfo.status === 'active' ? '🟢' : '🟡';
                    const label = `${status} GUID: ${guid} • ${guidInfo.hostname} [Solo GUID]`;
                    const opt = document.createElement('option');
                    opt.value = guidInfo.guid;
                    opt.textContent = label;
                    sel.appendChild(opt);
                }
            }
        }
        
        // Restaurar selección
        if (this.currentClientGuid && (this.clients.some(c => c.guid === this.currentClientGuid) || this.clientGuids.some(g => g.guid === this.currentClientGuid))) {
            sel.value = this.currentClientGuid;
            console.log('[ControlMaster] Restaurando selección:', this.currentClientGuid);
        } else if (prev && (this.clients.some(c => c.guid === prev) || this.clientGuids.some(g => g.guid === prev))) {
            sel.value = prev;
            this.currentClientGuid = prev;
            console.log('[ControlMaster] Restaurando selección previa:', prev);
        } else if (!this.currentClientGuid && this.clients.length === 1) {
            // Auto-selección si solo hay uno
            this.currentClientGuid = this.clients[0].guid;
            sel.value = this.currentClientGuid;
            console.log('[ControlMaster] Auto-seleccionando único cliente:', this.currentClientGuid);
        } else {
            this.currentClientGuid = null;
            console.log('[ControlMaster] Sin selección de cliente');
        }
        
        this.updateControlStatus();
    }

    syncSelectorWithGuid() {
        const sel = document.getElementById('client-select');
        if (sel && this.currentClientGuid) sel.value = this.currentClientGuid;
    }

    setupCommandButtons() {
        // Botón de reinicio
        const restartBtn = document.getElementById('restart-btn');
        if (restartBtn) {
            restartBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'restart' });
            });
        }

        // Botón de apagado
        const shutdownBtn = document.getElementById('shutdown-btn');
        if (shutdownBtn) {
            shutdownBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'shutdown' });
            });
        }

        // Botón de logout
        const logoutBtn = document.getElementById('logout-btn');
        if (logoutBtn) {
            logoutBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'logout' });
            });
        }

        // Botón de bloqueo de pantalla
        const lockBtn = document.getElementById('lock-btn');
        if (lockBtn) {
            lockBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'lock' });
            });
        }

        // Botón de abrir calculadora
        const calcBtn = document.getElementById('calc-btn');
        if (calcBtn) {
            calcBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'open_calc' });
            });
        }

        // Botón de abrir notepad
        const notepadBtn = document.getElementById('notepad-btn');
        if (notepadBtn) {
            notepadBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'open_notepad' });
            });
        }

        // Botón de captura de pantalla
        const screenshotBtn = document.getElementById('screenshot-btn');
        if (screenshotBtn) {
            screenshotBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'screenshot' });
            });
        }

        // Botón de información de discos
        const diskInfoBtn = document.getElementById('disk-info-btn');
        if (diskInfoBtn) {
            diskInfoBtn.addEventListener('click', () => {
                this.sendDiskInfoCommand();
            });
        }

        // Botón de información del sistema
        const sysinfoBtn = document.getElementById('sysinfo-btn');
        if (sysinfoBtn) {
            sysinfoBtn.addEventListener('click', () => {
                this.sendCommand('system', { action: 'sysinfo' });
            });
        }
    }

    sendCommand(commandType, data) {
        if (!this.currentClientGuid) {
            this.showNotification('⚠️ Selecciona un cliente primero', 'error');
            return;
        }

        const command = {
            type: commandType,
            guid: this.currentClientGuid,
            timestamp: new Date().toISOString(),
            ...data
        };

        console.log(`[ControlMaster] Enviando comando:`, command);
        
        // Enviar comando al servidor
        this.socket.emit('command', command);
        
        // Actualizar estadísticas
        this.stats.commandsSent++;
        this.updateStats();
        
        // Agregar a actividad
        this.addActivityFeed('command', `Comando ${data.action} enviado a ${this.currentClientGuid.substring(0, 8)}...`);
        
        // Mostrar notificación
        this.showNotification(`✓ Comando ${data.action} enviado`, 'success');
        
        // Actualizar log de comandos
        this.updateCommandLog(command);
    }

    updateControlStatus() {
        const statusElement = document.getElementById('control-status');
        if (statusElement) {
            if (this.currentClientGuid) {
                statusElement.innerHTML = `<i class="fas fa-circle"></i><span>Cliente: ${this.currentClientGuid.substring(0, 8)}...</span>`;
                statusElement.className = 'crm-status-indicator active';
            } else {
                statusElement.innerHTML = `<i class="fas fa-circle"></i><span>Sin cliente seleccionado</span>`;
                statusElement.className = 'crm-status-indicator';
            }
        }

        // Habilitar/deshabilitar botones
        const buttons = document.querySelectorAll('.crm-command-btn');
        buttons.forEach(btn => {
            btn.disabled = !this.currentClientGuid;
        });

        // Habilitar/deshabilitar quick actions
        const quickActions = document.querySelectorAll('.crm-action-btn');
        quickActions.forEach(btn => {
            btn.disabled = !this.currentClientGuid;
        });
    }

    updateCommandLog(command) {
        const logElement = document.getElementById('command-log');
        if (logElement) {
            // Remove empty state if exists
            const emptyState = logElement.querySelector('.crm-log-empty');
            if (emptyState) {
                emptyState.remove();
            }

            const logEntry = document.createElement('div');
            logEntry.className = 'log-entry';
            logEntry.innerHTML = `
                <span class="log-time">${new Date().toLocaleTimeString()}</span>
                <span class="log-command">${command.action}</span>
                <span class="log-guid">${command.guid.substring(0, 8)}...</span>
            `;
            
            // Agregar al inicio del log
            logElement.insertBefore(logEntry, logElement.firstChild);
            
            // Mantener solo los últimos 50 comandos
            while (logElement.children.length > 50) {
                logElement.removeChild(logElement.lastChild);
            }

            // Store in history
            this.commandHistory.unshift(command);
            if (this.commandHistory.length > 100) {
                this.commandHistory = this.commandHistory.slice(0, 100);
            }
        }
    }

    addActivityFeed(type, message) {
        // Evitar mensajes duplicados recientes (últimos 30 segundos)
        const now = new Date();
        const recentMessage = this.activityFeed.find(activity => 
            activity.type === type && 
            activity.message === message && 
            (now - activity.timestamp) < 30000 // 30 segundos
        );
        
        if (recentMessage) {
            console.log('[ControlMaster] Mensaje duplicado evitado:', message);
            return;
        }

        const activity = {
            type: type,
            message: message,
            timestamp: now,
            id: Date.now()
        };

        this.activityFeed.unshift(activity);
        if (this.activityFeed.length > 50) {
            this.activityFeed = this.activityFeed.slice(0, 50);
        }

        this.renderActivityFeed();
        
        // No auto-procesar discos desde el feed para evitar duplicados en UI
    }

    renderActivityFeed() {
        const feedElement = document.getElementById('activity-feed');
        if (!feedElement) return;

        const activeFilter = document.querySelector('.crm-feed-toggle.active')?.dataset.filter || 'all';
        const filteredActivities = this.activityFeed.filter(activity => {
            if (activeFilter === 'all') return true;
            return activity.type === activeFilter;
        });

        feedElement.innerHTML = '';
        
        if (filteredActivities.length === 0) {
            feedElement.innerHTML = '<div class="crm-feed-item"><div class="crm-feed-text">No hay actividad reciente</div></div>';
            return;
        }

        filteredActivities.forEach(activity => {
            const feedItem = document.createElement('div');
            feedItem.className = 'crm-feed-item';
            
            const iconClass = this.getActivityIcon(activity.type);
            const timeAgo = this.getTimeAgo(activity.timestamp);
            
            feedItem.innerHTML = `
                <div class="crm-feed-icon">
                    <i class="${iconClass}"></i>
                </div>
                <div class="crm-feed-content">
                    <div class="crm-feed-text">${activity.message}</div>
                    <div class="crm-feed-time">${timeAgo}</div>
                </div>
            `;
            
            feedElement.appendChild(feedItem);
        });
    }

    getActivityIcon(type) {
        const icons = {
            'command': 'fas fa-terminal',
            'connection': 'fas fa-link',
            'system': 'fas fa-cog',
            'error': 'fas fa-exclamation-triangle',
            'success': 'fas fa-check-circle'
        };
        return icons[type] || 'fas fa-info-circle';
    }

    getTimeAgo(timestamp) {
        const now = new Date();
        const diff = now - timestamp;
        const minutes = Math.floor(diff / 60000);
        const hours = Math.floor(diff / 3600000);
        
        if (minutes < 1) return 'Ahora mismo';
        if (minutes < 60) return `Hace ${minutes} min`;
        if (hours < 24) return `Hace ${hours}h`;
        return timestamp.toLocaleDateString();
    }

    filterActivityFeed(filter) {
        this.renderActivityFeed();
    }

    openClientViewer() {
        if (this.currentClientGuid) {
            window.open(`/clients/${this.currentClientGuid}`, '_blank');
            this.addActivityFeed('connection', `Vista de cliente abierta: ${this.currentClientGuid.substring(0, 8)}...`);
        }
    }

    openClientMonitor() {
        if (this.currentClientGuid) {
            // Switch to monitor view
            const monitorItem = document.querySelector('[data-view="monitor"]');
            if (monitorItem) {
                monitorItem.click();
            }
            this.addActivityFeed('connection', `Monitoreo iniciado: ${this.currentClientGuid.substring(0, 8)}...`);
        }
    }

    clearCommandLog() {
        const logElement = document.getElementById('command-log');
        if (logElement) {
            logElement.innerHTML = '<div class="crm-log-empty"><i class="fas fa-terminal"></i><p>Esperando comandos...</p></div>';
            this.commandHistory = [];
            this.addActivityFeed('system', 'Log de comandos limpiado');
        }
    }

    exportCommandLog() {
        if (this.commandHistory.length === 0) {
            this.showNotification('No hay comandos para exportar', 'error');
            return;
        }

        const csvContent = [
            'Timestamp,Action,GUID,Type',
            ...this.commandHistory.map(cmd => 
                `${cmd.timestamp},${cmd.action},${cmd.guid},${cmd.type}`
            )
        ].join('\n');

        const blob = new Blob([csvContent], { type: 'text/csv' });
        const url = window.URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `command-log-${new Date().toISOString().split('T')[0]}.csv`;
        a.click();
        window.URL.revokeObjectURL(url);

        this.addActivityFeed('system', 'Log de comandos exportado');
        this.showNotification('Log exportado exitosamente', 'success');
    }

    // Función para probar conexión con un GUID específico
    async testGuidConnection(guid) {
        try {
            console.log('[ControlMaster] Probando conexión con GUID:', guid);
            
            const response = await fetch(`/api/commands/${guid}/pull`, {
                method: 'POST',
                headers: {
                    'Authorization': 'Bearer supersecreto123',
                    'Content-Type': 'application/json'
                }
            });
            
            if (response.ok) {
                const data = await response.json();
                console.log('[ControlMaster] Respuesta del GUID:', data);
                this.addActivityFeed('connection', `GUID ${guid.substring(0, 8)}... responde correctamente`);
                return true;
            } else if (response.status === 204) {
                console.log('[ControlMaster] GUID responde pero sin comandos pendientes');
                this.addActivityFeed('connection', `GUID ${guid.substring(0, 8)}... conectado (sin comandos)`);
                return true;
            } else {
                console.warn('[ControlMaster] GUID no responde:', response.status);
                this.addActivityFeed('warning', `GUID ${guid.substring(0, 8)}... no responde (${response.status})`);
                return false;
            }
            
        } catch (error) {
            console.error('[ControlMaster] Error probando GUID:', error);
            this.addActivityFeed('error', `Error probando GUID ${guid.substring(0, 8)}...: ${error.message}`);
            return false;
        }
    }

    // Función para probar todos los GUIDs conectados
    async testAllGuids() {
        console.log('[ControlMaster] Probando todos los GUIDs conectados...');
        this.addActivityFeed('system', 'Probando conexión con todos los GUIDs...');
        
        const results = [];
        for (const guidInfo of this.clientGuids) {
            const isConnected = await this.testGuidConnection(guidInfo.guid);
            results.push({
                guid: guidInfo.guid,
                hostname: guidInfo.hostname,
                status: guidInfo.status,
                connected: isConnected
            });
            
            // Pequeña pausa entre pruebas
            await new Promise(resolve => setTimeout(resolve, 100));
        }
        
        const connectedCount = results.filter(r => r.connected).length;
        this.addActivityFeed('system', `Prueba completada: ${connectedCount}/${results.length} GUIDs responden`);
        
        return results;
    }

    /**
     * Obtiene el nombre del cliente por GUID
     */
    getClientName(guid) {
        if (!guid) return 'Cliente desconocido';
        
        // Buscar en clientes normales
        const client = this.clients.find(c => c.guid === guid);
        if (client) {
            return client.hostname || `Cliente ${guid.substring(0, 8)}...`;
        }
        
        // Buscar en GUIDs
        const guidInfo = this.clientGuids.find(g => g.guid === guid);
        if (guidInfo) {
            return guidInfo.hostname || `GUID ${guid.substring(0, 8)}...`;
        }
        
        return `Cliente ${guid.substring(0, 8)}...`;
    }

    /**
     * Verifica si un mensaje contiene información de discos
     */
    isDiskInfoMessage(message) {
        return message.includes('📀 Disco') || 
               message.includes('📁 Disco #') || 
               message.includes('💾 ') ||
               message.includes('📊 Total:') ||
               message.includes('Obteniendo información de discos') ||
               message.includes('Se encontraron') && message.includes('discos');
    }

    /**
     * Configura la funcionalidad de información de discos
     */
    setupDiskInfo() {
        const diskClientSelect = document.getElementById('disk-client-select');
        const refreshDiskInfoBtn = document.getElementById('refresh-disk-info-btn');
        const processDiskLogsBtn = document.getElementById('process-disk-logs-btn');
        
        if (diskClientSelect) {
            diskClientSelect.addEventListener('change', () => {
                const guid = diskClientSelect.value;
                if (guid) {
                    this.requestDiskInfo(guid);
                } else {
                    this.showDiskInfoPlaceholder();
                }
            });
        }
        
        if (refreshDiskInfoBtn) {
            refreshDiskInfoBtn.addEventListener('click', () => {
                const guid = diskClientSelect?.value;
                if (guid) {
                    this.requestDiskInfo(guid);
                }
            });
        }
        
        if (processDiskLogsBtn) {
            processDiskLogsBtn.addEventListener('click', () => {
                console.log('[ControlMaster] Procesando logs de discos manualmente...');
                this.processRecentDiskInfo();
            });
        }
    }

    /**
     * Pobla el selector de clientes para información de discos
     */
    populateDiskClientSelector() {
        const sel = document.getElementById('disk-client-select');
        if (!sel) return;
        
        console.log('[ControlMaster] Poblando selector de discos con', this.clients.length, 'clientes');
        
        // Limpiar opciones existentes
        sel.innerHTML = '<option value="">— Selecciona un cliente —</option>';
        
        // Agregar clientes normales
        this.clients.forEach(client => {
            const option = document.createElement('option');
            option.value = client.guid;
            option.textContent = `${client.hostname || 'Cliente'} (${client.guid.substring(0, 8)}...)`;
            sel.appendChild(option);
        });
        
        // Agregar GUIDs adicionales si no están en clientes normales
        this.clientGuids.forEach(guidInfo => {
            const exists = this.clients.some(c => c.guid === guidInfo.guid);
            if (!exists) {
                const option = document.createElement('option');
                option.value = guidInfo.guid;
                option.textContent = `GUID: ${guidInfo.hostname || 'Cliente'} (${guidInfo.guid.substring(0, 8)}...)`;
                sel.appendChild(option);
            }
        });
        
        console.log('[ControlMaster] Selector de discos actualizado con', sel.children.length - 1, 'opciones');
    }

    /**
     * Solicita información de discos a un cliente específico
     */
    async requestDiskInfo(guid) {
        if (!guid) return;
        
        this.showDiskInfoLoading();
        
        try {
            console.log('[ControlMaster] Solicitando información de discos para:', guid);
            
            const response = await fetch(`/api/commands/${guid}/info-disco`, {
                method: 'POST',
                headers: {
                    'Authorization': 'Bearer supersecreto123',
                    'Content-Type': 'application/json'
                }
            });
            
            if (response.ok) {
                const data = await response.json();
                console.log('[ControlMaster] Comando info-disco enviado:', data);
                this.addActivityFeed('success', `✅ Comando info-disco enviado a ${data.client}`);
                
                // Mostrar mensaje de espera y configurar polling para obtener logs
                this.showDiskInfoWaiting();
                this.startDiskInfoPolling(guid);
                
            } else {
                const errorData = await response.json().catch(() => ({ error: 'Error desconocido' }));
                console.error('[ControlMaster] Error enviando comando info-disco:', errorData);
                this.showDiskInfoError(`Error: ${errorData.error}`);
            }
        } catch (error) {
            console.error('[ControlMaster] Error en requestDiskInfo:', error);
            this.showDiskInfoError(`Error de red: ${error.message}`);
        }
    }

    /**
     * Muestra el placeholder cuando no hay cliente seleccionado
     */
    showDiskInfoPlaceholder() {
        const container = document.getElementById('disk-info-content');
        if (!container) return;
        
        container.innerHTML = `
            <div class="disk-info-placeholder">
                <i class="fas fa-hdd"></i>
                <h3>Selecciona un cliente</h3>
                <p>Elige un cliente de la lista para ver su información de discos</p>
            </div>
        `;
    }

    /**
     * Muestra el estado de carga
     */
    showDiskInfoLoading() {
        const container = document.getElementById('disk-info-content');
        if (!container) return;
        
        container.innerHTML = `
            <div class="disk-info-loading">
                <i class="fas fa-spinner fa-spin"></i>
                <h3>Enviando comando...</h3>
                <p>Solicitando información de discos al cliente</p>
            </div>
        `;
    }

    /**
     * Muestra el estado de espera
     */
    showDiskInfoWaiting() {
        const container = document.getElementById('disk-info-content');
        if (!container) return;
        
        container.innerHTML = `
            <div class="disk-info-loading">
                <i class="fas fa-clock"></i>
                <h3>Esperando respuesta...</h3>
                <p>El cliente está procesando la solicitud de información de discos</p>
                <small>Revisa los logs del cliente para ver la información detallada</small>
            </div>
        `;
    }

    /**
     * Muestra un error
     */
    showDiskInfoError(message) {
        const container = document.getElementById('disk-info-content');
        if (!container) return;
        
        container.innerHTML = `
            <div class="disk-info-error">
                <i class="fas fa-exclamation-triangle"></i>
                <h3>Error</h3>
                <p>${message}</p>
            </div>
        `;
    }

    /**
     * Procesa la respuesta de información de discos desde los logs
     */
    processDiskInfoFromLogs(logMessages) {
        try {
            console.log('[ControlMaster] Procesando información de discos desde logs');
            
            // Buscar mensajes relacionados con discos
            const diskMessages = logMessages.filter(msg => 
                msg.includes('📀 Disco') || 
                msg.includes('📁 Disco #') || 
                msg.includes('💾 ') ||
                msg.includes('📊 Total:')
            );
            
            if (diskMessages.length === 0) {
                this.showDiskInfoError('No se encontró información de discos en los logs');
                return;
            }
            
            // Parsear la información de discos
            const diskInfo = this.parseDiskInfoFromLogs(diskMessages);
            this.renderDiskInfo(diskInfo);
            
        } catch (error) {
            console.error('[ControlMaster] Error procesando información de discos:', error);
            this.showDiskInfoError('Error procesando información de discos');
        }
    }

    /**
     * Parsea la información de discos desde los mensajes de log
     */
    parseDiskInfoFromLogs(messages) {
        console.log('[ControlMaster] Parseando mensajes de discos:', messages);
        
        const disks = [];
        let currentDisk = null;
        let currentPartition = null;
        
        for (const message of messages) {
            console.log('[ControlMaster] Procesando mensaje:', message);
            
            // Buscar información de disco principal
            const diskMatch = message.match(/📀 Disco (\d+): (.+?) \(([^)]+)\) - (\d+) particiones/);
            if (diskMatch) {
                console.log('[ControlMaster] Encontrado disco:', diskMatch);
                currentDisk = {
                    index: parseInt(diskMatch[1]),
                    model: diskMatch[2],
                    size: diskMatch[3],
                    partitionCount: parseInt(diskMatch[4]),
                    partitions: []
                };
                disks.push(currentDisk);
                continue;
            }
            
            // Buscar información de partición
            const partitionMatch = message.match(/📁 Disco #(\d+), partición #(\d+) \(([^)]+)\) - (\d+) volúmenes/);
            if (partitionMatch && currentDisk) {
                console.log('[ControlMaster] Encontrada partición:', partitionMatch);
                currentPartition = {
                    name: `Disco #${partitionMatch[1]}, partición #${partitionMatch[2]}`,
                    size: partitionMatch[3],
                    volumeCount: parseInt(partitionMatch[4]),
                    volumes: []
                };
                currentDisk.partitions.push(currentPartition);
                continue;
            }
            
            // Buscar información de volumen
            const volumeMatch = message.match(/💾 ([A-Z]:) (.+?) - ([^)]+) \(([^)]+)\)/);
            if (volumeMatch && currentPartition) {
                console.log('[ControlMaster] Encontrado volumen:', volumeMatch);
                const volume = {
                    letter: volumeMatch[1],
                    name: volumeMatch[2],
                    size: volumeMatch[3],
                    usage: parseFloat(volumeMatch[4].replace('% usado', ''))
                };
                currentPartition.volumes.push(volume);
            }
        }
        
        console.log('[ControlMaster] Discos parseados:', disks);
        return disks;
    }

    /**
     * Renderiza la información de discos
     */
    renderDiskInfo(disks) {
        const container = document.getElementById('disk-info-content');
        if (!container) return;
        
        try {
            if (!disks || disks.length === 0) {
                this.showDiskInfoError('No se pudo obtener información de discos');
                return;
            }
            
            // Calcular estadísticas
            const totalVolumes = disks.reduce((sum, disk) => 
                sum + disk.partitions.reduce((pSum, partition) => pSum + partition.volumes.length, 0), 0
            );
            
            let html = `
                <div class="disk-info-summary">
                    <div class="disk-summary-card">
                        <div class="disk-summary-number">${disks.length}</div>
                        <div class="disk-summary-label">Discos</div>
                    </div>
                    <div class="disk-summary-card">
                        <div class="disk-summary-number">${totalVolumes}</div>
                        <div class="disk-summary-label">Volúmenes</div>
                    </div>
                    <div class="disk-summary-card">
                        <div class="disk-summary-number">${disks[0]?.size || 'N/A'}</div>
                        <div class="disk-summary-label">Tamaño Total</div>
                    </div>
                </div>
                <div class="disk-list">
            `;
            
            disks.forEach(disk => {
                html += this.renderDiskItem(disk);
            });
            
            html += '</div>';
            container.innerHTML = html;
            
            // Wire volume clicks to open file manager
            const volumes = container.querySelectorAll('.volume-item');
            volumes.forEach(v => {
                v.addEventListener('click', () => {
                    const letterEl = v.querySelector('.volume-name');
                    if (!letterEl) return;
                    const letter = (letterEl.textContent || '').trim().split(' ')[0];
                    if (letter && this.currentClientGuid) {
                        this.openFileManager(letter + '\\');
                    }
                });
            });

            // Mostrar mensaje de éxito
            this.addActivityFeed('success', `✅ Información de discos mostrada para ${disks.length} disco(s)`);
            
        } catch (error) {
            console.error('[ControlMaster] Error renderizando información de discos:', error);
            this.showDiskInfoError('Error procesando información de discos');
        }
    }

    /**
     * Renderiza un elemento de disco individual
     */
    renderDiskItem(disk) {
        let html = `
            <div class="disk-item">
                <div class="disk-header">
                    <div class="disk-icon">
                        <i class="fas fa-hdd"></i>
                    </div>
                    <div class="disk-info">
                        <div class="disk-name">Disco ${disk.index}: ${disk.model}</div>
                        <div class="disk-details">${disk.partitionCount || disk.partitions?.length || 0} particiones</div>
                    </div>
                    <div class="disk-size">${disk.size}</div>
                </div>
        `;
        
        // Si tiene particiones detalladas, mostrarlas
        if (disk.partitions && disk.partitions.length > 0) {
            html += '<div class="partition-list">';
            
            disk.partitions.forEach(partition => {
                html += `
                    <div class="partition-item">
                        <div class="partition-header">
                            <div class="partition-icon">
                                <i class="fas fa-folder"></i>
                            </div>
                            <div class="partition-name">${partition.name}</div>
                            <div class="partition-size">${partition.size}</div>
                        </div>
                `;
                
                if (partition.volumes && partition.volumes.length > 0) {
                    html += '<div class="volume-list">';
                    partition.volumes.forEach(volume => {
                        const usageClass = volume.usage > 90 ? 'critical' : volume.usage > 80 ? 'high' : '';
                        html += `
                            <div class="volume-item" data-volume-letter="${volume.letter}">
                                <div class="volume-icon">
                                    <i class="fas fa-usb"></i>
                                </div>
                                <div class="volume-info">
                                    <div class="volume-name">${volume.letter} ${volume.name}</div>
                                    <div class="volume-details">${volume.size}</div>
                                    <div class="volume-usage">${volume.usage}% usado</div>
                                    <div class="usage-bar">
                                        <div class="usage-fill ${usageClass}" style="width: ${volume.usage}%"></div>
                                    </div>
                                </div>
                            </div>
                        `;
                    });
                    html += '</div>';
                }
                
                html += '</div>';
            });
            
            html += '</div>';
        }
        
        html += '</div>';
        return html;
    }


    /**
     * Inicia el polling para obtener logs de discos del cliente
     */
    startDiskInfoPolling(guid) {
        console.log('[ControlMaster] Iniciando polling para logs de discos del cliente:', guid);
        
        let attempts = 0;
        const maxAttempts = 30; // 30 segundos máximo
        const pollInterval = 1000; // 1 segundo
        
        const pollForDiskLogs = async () => {
            attempts++;
            console.log(`[ControlMaster] Intento ${attempts}/${maxAttempts} - Buscando logs de discos`);
            
            try {
                // Obtener logs recientes del cliente desde el servidor
                const response = await fetch(`/api/clients/${guid}/logs`, {
                    method: 'GET',
                    headers: {
                        'Authorization': 'Bearer supersecreto123'
                    }
                });
                
                if (response.ok) {
                    const logs = await response.json();
                    console.log('[ControlMaster] Logs obtenidos del cliente:', logs);
                    
                    // Buscar logs relacionados con discos
                    const diskLogs = logs.filter(log => 
                        this.isDiskInfoMessage(log.message || log)
                    );
                    
                    if (diskLogs.length > 0) {
                        console.log('[ControlMaster] Logs de discos encontrados:', diskLogs);
                        const messages = diskLogs.map(log => log.message || log);
                        this.processDiskInfoFromLogs(messages);
                        return; // Salir del polling
                    }
                }
                
                // Si no se encontraron logs de discos y no hemos alcanzado el máximo
                if (attempts < maxAttempts) {
                    setTimeout(pollForDiskLogs, pollInterval);
                } else {
                    console.log('[ControlMaster] Timeout esperando logs de discos');
                    this.showDiskInfoError('Timeout: No se recibieron logs de discos del cliente');
                }
                
            } catch (error) {
                console.error('[ControlMaster] Error en polling de logs:', error);
                if (attempts < maxAttempts) {
                    setTimeout(pollForDiskLogs, pollInterval);
                } else {
                    this.showDiskInfoError('Error obteniendo logs del cliente: ' + error.message);
                }
            }
        };
        
        // Iniciar polling después de 2 segundos para dar tiempo al cliente
        setTimeout(pollForDiskLogs, 2000);
    }

    // === File Manager Integration ===
    async openFileManager(initialPath = '') {
        if (!this.currentClientGuid) {
            this.showNotification('Selecciona un cliente primero', 'error');
            return;
        }

        this.fmState = {
            guid: this.currentClientGuid,
            // Si no se pasa una ruta inicial, usar C:\ por defecto para evitar contenido vacío
            path: initialPath && initialPath.trim() ? initialPath : 'C:\\'
        };

        const modal = document.getElementById('fm-modal');
        const backdrop = document.getElementById('fm-backdrop');
        if (modal && backdrop) {
            modal.style.left = '30px';
            modal.style.top = '30px';
            modal.style.display = 'flex';
            backdrop.style.display = 'block';
        }

        await this.refreshFileManager();

        // Wire header drag
        this.initDragForFileManager();

        // Wire up button
        const upBtn = document.getElementById('fm-up-btn');
        if (upBtn) {
            upBtn.onclick = () => this.navigateUp();
        }
    }

    async refreshFileManager() {
        const list = document.getElementById('fm-list');
        const breadcrumb = document.getElementById('fm-breadcrumb');
        if (!list || !breadcrumb) return;

        list.innerHTML = '<div style="padding:10px; color:#ccc;"><i class="fas fa-spinner fa-spin"></i> Cargando...</div>';

        try {
            const params = this.fmState.path ? `?path=${encodeURIComponent(this.fmState.path)}` : '';
            const res = await fetch(`/api/clients/${this.fmState.guid}/fs${params}`, {
                headers: { 'Authorization': 'Bearer supersecreto123' }
            });
            const data = await res.json();
            if (!res.ok) {
                const errMsg = (data && data.error) ? data.error : `HTTP ${res.status}`;
                throw new Error(errMsg);
            }

            // Breadcrumb
            this.renderBreadcrumb(data.cwd || '');

            // List
            list.innerHTML = '';
            const entries = Array.isArray(data.entries) ? data.entries : [];
            if (entries.length === 0) {
                list.innerHTML = '<div style="padding:10px; color:#777;">Vacío</div>';
                return;
            }

            entries.forEach(e => {
                const row = document.createElement('div');
                row.className = 'fm-row';
                row.style.cssText = 'display:flex; align-items:center; gap:10px; padding:8px; border-bottom:1px solid rgba(0,255,136,0.08); cursor:pointer;';
                row.innerHTML = `
                    <i class="${e.type === 'dir' || e.type === 'drive' ? 'fas fa-folder' : 'fas fa-file'}" style="color:${e.type === 'file' ? '#bbb' : '#00ff88'};"></i>
                    <div style="flex:1; overflow:hidden; text-overflow:ellipsis; white-space:nowrap;">${e.name}</div>
                    <div style="color:#777; font-size:0.85rem; min-width:120px; text-align:right;">${e.type === 'file' ? (e.size || 0) + ' B' : e.type}</div>
                `;
                row.addEventListener('click', () => {
                    if (e.type === 'dir' || e.type === 'drive') {
                        this.fmState.path = e.path;
                        this.refreshFileManager();
                    }
                });
                list.appendChild(row);
            });
        } catch (err) {
            list.innerHTML = `<div style="padding:10px; color:#e74c3c;">Error: ${err.message}</div>`;
        }
    }

    renderBreadcrumb(cwd) {
        const breadcrumb = document.getElementById('fm-breadcrumb');
        if (!breadcrumb) return;

        if (!cwd) {
            breadcrumb.innerHTML = '<span style="color:#00ff88;">Unidades</span>';
            return;
        }

        const parts = cwd.replace(/\\\\/g, '\\').split('\\').filter(Boolean);
        let pathAcc = '';
        const frag = document.createDocumentFragment();

        // Drive
        if (parts.length > 0) {
            const drive = parts[0].endsWith(':') ? parts[0] + '\\' : parts[0] + '\\';
            pathAcc = drive;
            const a = document.createElement('a');
            a.href = '#';
            a.textContent = drive;
            a.style.color = '#00ff88';
            a.onclick = (e) => { e.preventDefault(); this.fmState.path = drive; this.refreshFileManager(); };
            frag.appendChild(a);
        }

        for (let i = 1; i < parts.length; i++) {
            const sep = document.createElement('span');
            sep.textContent = ' \\ ';
            sep.style.color = '#666';
            frag.appendChild(sep);

            pathAcc += parts[i] + '\\';
            const a = document.createElement('a');
            a.href = '#';
            a.textContent = parts[i];
            a.style.color = '#ccc';
            a.onclick = (e) => { e.preventDefault(); this.fmState.path = pathAcc; this.refreshFileManager(); };
            frag.appendChild(a);
        }

        breadcrumb.innerHTML = '';
        breadcrumb.appendChild(frag);
    }

    navigateUp() {
        if (!this.fmState) return;
        const p = (this.fmState.path || '').replace(/\\\\/g, '\\');
        if (!p) return; // already at drives
        const trimmed = p.endsWith('\\') ? p.slice(0, -1) : p;
        const idx = trimmed.lastIndexOf('\\');
        if (idx <= 1) { // go to drives
            this.fmState.path = '';
        } else {
            this.fmState.path = trimmed.slice(0, idx + 1);
        }
        this.refreshFileManager();
    }

    initDragForFileManager() {
        const modal = document.getElementById('fm-modal');
        const header = document.getElementById('fm-modal-header');
        if (!modal || !header) return;
        let dragging = false, startX = 0, startY = 0, startLeft = 0, startTop = 0;
        function clamp(n, min, max) { return Math.max(min, Math.min(max, n)); }
        header.addEventListener('mousedown', (e) => {
            dragging = true;
            startX = e.clientX; startY = e.clientY;
            startLeft = parseInt(modal.style.left || '30', 10);
            startTop = parseInt(modal.style.top || '30', 10);
            e.preventDefault();
        });
        window.addEventListener('mousemove', (e) => {
            if (!dragging) return;
            const dx = e.clientX - startX;
            const dy = e.clientY - startY;
            const vw = window.innerWidth, vh = window.innerHeight;
            const w = modal.offsetWidth, h = modal.offsetHeight;
            modal.style.left = clamp(startLeft + dx, 0, vw - w) + 'px';
            modal.style.top = clamp(startTop + dy, 0, vh - h) + 'px';
        });
        window.addEventListener('mouseup', () => { dragging = false; });
    }

    /**
     * Procesa información de discos reciente desde el activity feed
     */
    processRecentDiskInfo() {
        try {
            // Obtener mensajes recientes del activity feed (últimos 2 minutos)
            const now = new Date();
            const recentMessages = this.activityFeed
                .filter(activity => 
                    activity.type === 'system' && 
                    (now - activity.timestamp) < 120000 && // 2 minutos
                    this.isDiskInfoMessage(activity.message)
                )
                .map(activity => activity.message)
                .reverse(); // Ordenar cronológicamente
            
            console.log('[ControlMaster] Mensajes de discos encontrados:', recentMessages);
            
            if (recentMessages.length > 0) {
                console.log('[ControlMaster] Procesando', recentMessages.length, 'mensajes de discos recientes');
                this.processDiskInfoFromLogs(recentMessages);
            } else {
                console.log('[ControlMaster] No se encontraron mensajes de discos recientes');
                // Mostrar mensaje de que no se encontró información
                this.showDiskInfoError('No se encontró información de discos en los logs recientes');
            }
        } catch (error) {
            console.error('[ControlMaster] Error procesando información de discos reciente:', error);
            this.showDiskInfoError('Error procesando información de discos: ' + error.message);
        }
    }

    showNotification(message, type = 'info') {
        // Crear notificación temporal
        const notification = document.createElement('div');
        notification.className = `notification notification-${type}`;
        notification.textContent = message;
        
        // Agregar al DOM
        document.body.appendChild(notification);
        
        // Mostrar con animación
        setTimeout(() => {
            notification.classList.add('show');
        }, 100);
        
        // Remover después de 3 segundos
        setTimeout(() => {
            notification.classList.remove('show');
            setTimeout(() => {
                document.body.removeChild(notification);
            }, 300);
        }, 3000);
    }

    /**
     * Envía comando info-disco al cliente seleccionado
     */
    async sendDiskInfoCommand() {
        if (!this.currentClientGuid) {
            this.showNotification('Selecciona un cliente primero', 'error');
            return;
        }

        try {
            console.log('[ControlMaster] Enviando comando info-disco a:', this.currentClientGuid);
            this.addActivityFeed('command', `Enviando comando info-disco a ${this.getClientName(this.currentClientGuid)}`);

            const response = await fetch(`/api/commands/${this.currentClientGuid}/info-disco`, {
                method: 'POST',
                headers: {
                    'Authorization': 'Bearer supersecreto123',
                    'Content-Type': 'application/json'
                }
            });

            if (response.ok) {
                const data = await response.json();
                console.log('[ControlMaster] Comando info-disco enviado:', data);
                
                this.addActivityFeed('success', `✅ Comando info-disco enviado a ${data.client}`);
                this.showNotification(`Comando info-disco enviado a ${data.client}`, 'success');
                
                // Actualizar estadísticas
                this.updateStats();
            } else {
                const errorData = await response.json().catch(() => ({ error: 'Error desconocido' }));
                console.error('[ControlMaster] Error enviando comando info-disco:', errorData);
                
                this.addActivityFeed('error', `❌ Error enviando comando info-disco: ${errorData.error}`);
                this.showNotification(`Error: ${errorData.error}`, 'error');
            }
        } catch (error) {
            console.error('[ControlMaster] Error en sendDiskInfoCommand:', error);
            this.addActivityFeed('error', `❌ Error de red enviando comando info-disco: ${error.message}`);
            this.showNotification(`Error de red: ${error.message}`, 'error');
        }
    }
}

// Global functions for UI integration
function refreshClients() {
    if (window.controlMaster && typeof window.controlMaster.refreshClients === 'function') {
        window.controlMaster.refreshClients();
    }
}

function exportCommandLog() {
    if (window.controlMaster && typeof window.controlMaster.exportCommandLog === 'function') {
        window.controlMaster.exportCommandLog();
    }
}

function testAllGuids() {
    if (window.controlMaster && typeof window.controlMaster.testAllGuids === 'function') {
        window.controlMaster.testAllGuids();
    }
}

function sendDiskInfoCommand() {
    if (window.controlMaster && typeof window.controlMaster.sendDiskInfoCommand === 'function') {
        window.controlMaster.sendDiskInfoCommand();
    }
}

async function debugClients() {
    console.log('=== DEBUG CLIENTES ===');
    
    try {
        // Probar endpoint /clients
        const res = await fetch('/clients');
        console.log('Status:', res.status, res.statusText);
        
        const clients = await res.json();
        console.log('Clientes encontrados:', clients);
        console.log('Número de clientes:', clients.length);
        
        // Probar endpoint /api/clients/guids
        const guidRes = await fetch('/api/clients/guids');
        console.log('GUIDs Status:', guidRes.status, guidRes.statusText);
        
        const guids = await guidRes.json();
        console.log('GUIDs encontrados:', guids);
        console.log('Número de GUIDs:', guids.length);
        
        // Mostrar en UI
        if (window.controlMaster) {
            window.controlMaster.addActivityFeed('system', `Debug: ${clients.length} clientes, ${guids.length} GUIDs`);
        }
        
    } catch (error) {
        console.error('Error en debug:', error);
        if (window.controlMaster) {
            window.controlMaster.addActivityFeed('error', `Debug error: ${error.message}`);
        }
    }
}

// Inicializar cuando el DOM esté listo
document.addEventListener('DOMContentLoaded', () => {
    if (typeof socket !== 'undefined') {
        window.controlMaster = new ControlMaster(socket);
    }
});

