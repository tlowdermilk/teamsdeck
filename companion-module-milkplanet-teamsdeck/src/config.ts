import { Regex, type SomeCompanionConfigField } from '@companion-module/base'

export interface TeamsDeckConfig {
	host: string
	port: number
	token: string
}

export function getConfigFields(): SomeCompanionConfigField[] {
	return [
		{
			type: 'static-text',
			id: 'info',
			width: 12,
			label: 'About',
			value:
				'This connection talks to the <b>TeamsDeck Bridge</b> tray app, which is what actually drives Microsoft Teams. ' +
				'The bridge listens on loopback only, so Companion must run on the same PC as the bridge and Teams.',
		},
		{
			type: 'textinput',
			id: 'host',
			label: 'Bridge Host',
			width: 6,
			default: '127.0.0.1',
			regex: Regex.IP,
			tooltip: 'The bridge only accepts loopback connections, so leave this as 127.0.0.1.',
		},
		{
			type: 'number',
			id: 'port',
			label: 'Bridge Port',
			width: 6,
			default: 5123,
			min: 1,
			max: 65535,
			tooltip: 'Must match the WebSocket Port shown in the bridge Settings card.',
		},
		{
			type: 'textinput',
			id: 'token',
			label: 'Client Token',
			width: 12,
			default: '',
			tooltip: 'Copy this from the Client Token box in the bridge Settings card.',
		},
		{
			type: 'static-text',
			id: 'tokenInfo',
			width: 12,
			label: '',
			value:
				'The token is only enforced when <i>Require token from clients</i> is ticked in the bridge. ' +
				'Pasting it anyway is recommended - it lets the bridge label this connection in its log.',
		},
	]
}
