#!/usr/bin/env python3
"""Confere a consulta local com um Keycloak simulado."""
import concurrent.futures
import http.client
import json
import os
import socket
import subprocess
import sys
import threading
import time
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

RAIZ = Path(__file__).resolve().parent.parent
CPF = '00123456789'
EMAIL = 'exemplo@uniplus-test.local'
SENHA = 'senha-local'
SEGREDO = 'segredo-local'
CONTA = {'id': 'conta-1', 'firstName': 'Pessoa', 'lastName': 'Exemplo',
         'email': EMAIL, 'enabled': True, 'attributes': {'cpf': [CPF]}}


class KeycloakSimulado(BaseHTTPRequestHandler):
    cenario = 'encontrada'

    def log_message(self, format, *args):
        pass

    def enviar(self, codigo, dados):
        corpo = json.dumps(dados).encode()
        self.send_response(codigo)
        self.send_header('Content-Length', str(len(corpo)))
        self.end_headers()
        self.wfile.write(corpo)

    def do_POST(self):
        if self.path != '/realms/master/protocol/openid-connect/token':
            self.enviar(404, {})
            return
        corpo = self.rfile.read(int(self.headers['Content-Length'])).decode()
        campos = parse_qs(corpo, keep_blank_values=True)
        if campos != {'grant_type': ['password'], 'client_id': ['admin-cli'],
                      'username': ['admin'], 'password': [SENHA]}:
            self.enviar(401, {})
            return
        self.enviar(503, {}) if self.cenario == 'indisponivel' else self.enviar(200, {'access_token': 'admin-token'})

    def do_GET(self):
        pedido = urlsplit(self.path)
        if pedido.path != '/admin/realms/unifesspa/users':
            self.enviar(404, {})
            return
        campos = parse_qs(pedido.query, keep_blank_values=True)
        if (self.headers.get_all('Authorization') != ['Bearer admin-token']
                or campos.get('briefRepresentation') != ['false'] or campos.get('max') != ['100']):
            self.enviar(401, {})
            return
        cenario = self.cenario
        conta = dict(CONTA)
        if cenario == 'invalido':
            self.enviar(200, {})
            return
        if cenario == 'ausente':
            self.enviar(200, [])
            return
        if cenario == 'segunda' and campos.get('first') == ['0']:
            self.enviar(200, [{'enabled': False}] * 100)
            return
        if cenario == 'desativada':
            conta['enabled'] = False
        if cenario == 'sem_email':
            conta.pop('email')
        if cenario == 'zero':
            conta['attributes'] = {'cpf': ['123456789']}
        self.enviar(200, [conta, conta] if cenario == 'duas' else [conta])


def porta_livre():
    with socket.socket() as conexao:
        conexao.bind(('127.0.0.1', 0))
        return conexao.getsockname()[1]


class ConsultaDeContaTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.keycloak = ThreadingHTTPServer(('127.0.0.1', 0), KeycloakSimulado)
        cls.thread = threading.Thread(target=cls.keycloak.serve_forever, daemon=True)
        cls.thread.start()
        cls.porta = porta_livre()
        cls.saidas = []
        cls.iniciar()

    @classmethod
    def iniciar(cls):
        ambiente = dict(os.environ, CONSULTA_PORTA=str(cls.porta), CONSULTA_ENDERECO='127.0.0.1',
                        CONSULTA_KEYCLOAK_URL=f'http://127.0.0.1:{cls.keycloak.server_port}',
                        CONTAS_POR_CPF_CLIENT_ID='cliente', CONTAS_POR_CPF_CLIENT_SECRET=SEGREDO,
                        KEYCLOAK_ADMIN='admin', KEYCLOAK_ADMIN_PASSWORD=SENHA, PYTHONDONTWRITEBYTECODE='1')
        cls.processo = subprocess.Popen([sys.executable, str(RAIZ / 'docker/keycloak/consulta-de-conta/servico.py')],
                                       env=ambiente, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        for _ in range(100):
            if cls.processo.poll() is not None:
                raise RuntimeError('serviço não iniciou')
            try:
                with socket.create_connection(('127.0.0.1', cls.porta), timeout=0.1):
                    return
            except OSError:
                time.sleep(0.02)
        raise RuntimeError('serviço não iniciou')

    @classmethod
    def parar(cls):
        cls.processo.terminate()
        saida, _ = cls.processo.communicate(timeout=3)
        cls.saidas.append(saida.decode())

    @classmethod
    def tearDownClass(cls):
        cls.parar()
        cls.keycloak.shutdown()
        cls.keycloak.server_close()
        cls.thread.join(timeout=3)

    def setUp(self):
        KeycloakSimulado.cenario = 'encontrada'
        self.token = self.obter_token()

    def pedido(self, caminho, corpo, token=None, blocos=False):
        conexao = http.client.HTTPConnection('127.0.0.1', self.porta, timeout=3)
        cabecalhos = {'Authorization': 'Bearer ' + token} if token else {}
        if blocos:
            corpo = [corpo[:5], corpo[5:]]
        conexao.request('POST', caminho, body=corpo, headers=cabecalhos, encode_chunked=blocos)
        resposta = conexao.getresponse()
        resultado = resposta.status, json.loads(resposta.read())
        conexao.close()
        return resultado

    def obter_token(self, segredo=SEGREDO):
        corpo = f'grant_type=client_credentials&client_id=cliente&client_secret={segredo}'.encode()
        codigo, resposta = self.pedido('/token', corpo)
        return resposta['access_token'] if codigo == 200 else None

    def consulta(self, cpf=CPF, blocos=False):
        return self.pedido('/consulta', json.dumps({'cpf': cpf}).encode(), self.token, blocos)

    def test_encontrada(self):
        self.assertEqual(self.consulta(), (200, {'contaId': 'conta-1', 'nome': 'Pessoa Exemplo', 'email': EMAIL}))

    def test_sem_email(self):
        KeycloakSimulado.cenario = 'sem_email'
        self.assertEqual(self.consulta()[1], {'contaId': 'conta-1', 'nome': 'Pessoa Exemplo', 'email': None})

    def test_ausente(self):
        KeycloakSimulado.cenario = 'ausente'
        self.assertEqual(self.consulta()[0], 404)

    def test_duas_contas(self):
        KeycloakSimulado.cenario = 'duas'
        self.assertEqual(self.consulta()[0], 404)

    def test_conta_desativada(self):
        KeycloakSimulado.cenario = 'desativada'
        self.assertEqual(self.consulta()[0], 404)

    def test_segunda_pagina(self):
        KeycloakSimulado.cenario = 'segunda'
        self.assertEqual(self.consulta()[0], 200)

    def test_zeros_a_esquerda(self):
        KeycloakSimulado.cenario = 'zero'
        self.assertEqual(self.consulta()[0], 200)

    def test_keycloak_indisponivel(self):
        KeycloakSimulado.cenario = 'indisponivel'
        self.assertEqual(self.consulta()[0], 503)

    def test_pagina_invalida(self):
        KeycloakSimulado.cenario = 'invalido'
        self.assertEqual(self.consulta()[0], 503)

    def test_token_errado(self):
        self.assertEqual(self.pedido('/consulta', b'invalido', 'errado')[0], 401)

    def test_token_anterior(self):
        self.assertEqual(self.pedido('/consulta', b'invalido', 'token-anterior')[0], 401)

    def test_cpf_invalido(self):
        self.assertEqual(self.consulta('invalido')[0], 400)

    def test_credencial_correta(self):
        self.assertTrue(self.token)
        corpo = f'grant_type=client_credentials&client_id=cliente&client_secret={SEGREDO}'.encode()
        self.assertEqual(self.pedido('/token', corpo)[1]['expires_in'], 3600)

    def test_credencial_errada(self):
        self.assertIsNone(self.obter_token('errado'))

    def test_corpo_em_blocos(self):
        self.assertEqual(self.consulta(blocos=True)[0], 200)

    def test_corpo_grande(self):
        self.assertEqual(self.pedido('/consulta', b' ' * 4097, self.token)[0], 400)
        self.assertEqual(self.pedido('/consulta', b' ' * 4097, self.token, True)[0], 400)

    def test_rota_desconhecida(self):
        self.assertEqual(self.pedido('/outra', b'')[0], 400)

    def test_dois_pedidos_ao_mesmo_tempo(self):
        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as executor:
            resultados = list(executor.map(lambda _: self.consulta()[0], range(2)))
        self.assertEqual(resultados, [200, 200])

    def test_token_recusado_apos_reinicio(self):
        anterior = self.token
        type(self).parar()
        type(self).iniciar()
        self.assertEqual(self.pedido('/consulta', b'', anterior)[0], 401)
        self.assertNotEqual(anterior, self.obter_token())

    def test_saida_sem_dados(self):
        KeycloakSimulado.cenario = 'invalido'
        self.consulta()
        token = self.token
        type(self).parar()
        saida = ''.join(self.saidas)
        for dado in (CPF, EMAIL, token, SENHA, SEGREDO, 'admin-token'):
            self.assertNotIn(dado, saida)
        type(self).iniciar()

    def test_bloco_malformado(self):
        with socket.create_connection(('127.0.0.1', self.porta), timeout=3) as conexao:
            requisicao = (f'POST /consulta HTTP/1.1\r\nHost: localhost\r\nAuthorization: Bearer {self.token}\r\n'
                          'Transfer-Encoding: chunked\r\n\r\nX\r\n').encode()
            conexao.sendall(requisicao)
            self.assertIn(b' 400 ', conexao.recv(1024))


if __name__ == '__main__':
    unittest.main()
