#!/usr/bin/env python3
"""Consulta local de contas no Keycloak."""
import hmac
import json
import os
import re
import secrets
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import parse_qs, urlencode
from urllib.request import HTTPRedirectHandler, ProxyHandler, Request, build_opener

TOKEN = secrets.token_urlsafe(32)
LIMITE = 4096
KEYCLOAK = os.environ.get('CONSULTA_KEYCLOAK_URL', 'http://keycloak:8080').rstrip('/')


class SemRedirecionamento(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


ABRIDOR = build_opener(ProxyHandler({}), SemRedirecionamento())


def chamada(caminho, dados=None, token=None):
    cabecalhos = {'Authorization': 'Bearer ' + token} if token else {}
    requisicao = Request(KEYCLOAK + caminho, data=dados, headers=cabecalhos)
    with ABRIDOR.open(requisicao, timeout=2) as resposta:
        return json.load(resposta)


def token_do_keycloak():
    dados = urlencode({'grant_type': 'password', 'client_id': 'admin-cli',
                       'username': os.environ['KEYCLOAK_ADMIN'],
                       'password': os.environ['KEYCLOAK_ADMIN_PASSWORD']}).encode()
    token = chamada('/realms/master/protocol/openid-connect/token', dados)['access_token']
    if not isinstance(token, str) or not re.fullmatch(r'[A-Za-z0-9._-]+', token):
        raise ValueError('token inválido')
    return token


def conferir_pagina(pagina):
    if not isinstance(pagina, list) or len(pagina) > 100:
        raise ValueError('página inválida')
    for conta in pagina:
        if not isinstance(conta, dict) or not isinstance(conta.get('enabled'), bool):
            raise ValueError('conta inválida')
        atributos = conta.get('attributes')
        if atributos is not None and not isinstance(atributos, dict):
            raise ValueError('atributos inválidos')
        cpfs = (atributos or {}).get('cpf')
        if cpfs is not None and (not isinstance(cpfs, list) or any(not isinstance(c, str) for c in cpfs)):
            raise ValueError('atributos inválidos')


def corresponde(conta, cpf):
    if not conta['enabled']:
        return False
    for valor in (conta.get('attributes') or {}).get('cpf') or []:
        numeros = re.sub(r'[^0-9]', '', valor)
        if 7 <= len(numeros) <= 11 and numeros.zfill(11) == cpf:
            return True
    return False


def projetar(conta):
    identificador = conta.get('id')
    nome = ' '.join(v for v in (conta.get('firstName'), conta.get('lastName')) if isinstance(v, str) and v)
    email = conta.get('email')
    if not isinstance(identificador, str) or not identificador or not nome or (email is not None and not isinstance(email, str)):
        raise ValueError('conta inválida')
    return {'contaId': identificador, 'nome': nome, 'email': email}


def consultar(cpf):
    token = token_do_keycloak()
    primeiro = 0
    encontradas = []
    while True:
        caminho = '/admin/realms/unifesspa/users?' + urlencode(
            {'briefRepresentation': 'false', 'first': primeiro, 'max': 100})
        pagina = chamada(caminho, token=token)
        conferir_pagina(pagina)
        encontradas.extend(conta for conta in pagina if corresponde(conta, cpf))
        if len(pagina) < 100:
            break
        primeiro += len(pagina)
    return projetar(encontradas[0]) if len(encontradas) == 1 else None


class Servico(BaseHTTPRequestHandler):
    def log_message(self, format, *args):
        pass

    def responder(self, codigo, dados=None):
        corpo = json.dumps(dados if dados is not None else {}).encode()
        self.send_response(codigo)
        self.send_header('Content-Type', 'application/json')
        self.send_header('Content-Length', str(len(corpo)))
        self.send_header('Cache-Control', 'no-store')
        self.end_headers()
        self.wfile.write(corpo)

    def ler_blocos(self):
        corpo = bytearray()
        while True:
            linha = self.rfile.readline(128)
            if not re.fullmatch(rb'[0-9a-fA-F]+(?:;[^\r\n]*)?\r\n', linha):
                raise ValueError('bloco inválido')
            tamanho = int(linha[:-2].split(b';', 1)[0], 16)
            if len(corpo) + tamanho > LIMITE:
                raise ValueError('corpo grande')
            if tamanho == 0:
                if self.rfile.readline(128) != b'\r\n':
                    raise ValueError('fim inválido')
                return bytes(corpo)
            bloco = self.rfile.read(tamanho)
            if len(bloco) != tamanho or self.rfile.read(2) != b'\r\n':
                raise ValueError('bloco incompleto')
            corpo.extend(bloco)

    def ler_corpo(self):
        tamanhos = self.headers.get_all('Content-Length', [])
        transferencias = self.headers.get_all('Transfer-Encoding', [])
        if transferencias:
            if tamanhos or len(transferencias) != 1 or transferencias[0].lower() != 'chunked':
                raise ValueError('transferência inválida')
            return self.ler_blocos()
        if len(tamanhos) != 1 or not re.fullmatch(r'[0-9]{1,4}', tamanhos[0]):
            raise ValueError('tamanho inválido')
        tamanho = int(tamanhos[0])
        if tamanho > LIMITE:
            raise ValueError('corpo grande')
        corpo = self.rfile.read(tamanho)
        if len(corpo) != tamanho:
            raise ValueError('corpo incompleto')
        return corpo

    def emitir_token(self, corpo):
        texto = corpo.decode('utf-8')
        if re.search(r'%(?![0-9a-fA-F]{2})', texto):
            raise ValueError('formulário inválido')
        campos = parse_qs(texto, keep_blank_values=True, encoding='utf-8', errors='strict')
        certo = (campos.get('grant_type', [''])[-1] == 'client_credentials'
                 and hmac.compare_digest(campos.get('client_id', [''])[-1].encode(), os.environ['CONTAS_POR_CPF_CLIENT_ID'].encode())
                 and hmac.compare_digest(campos.get('client_secret', [''])[-1].encode(), os.environ['CONTAS_POR_CPF_CLIENT_SECRET'].encode()))
        self.responder(200, {'access_token': TOKEN, 'expires_in': 3600}) if certo else self.responder(401)

    def consultar_conta(self, corpo):
        pedido = json.loads(corpo)
        cpf = pedido.get('cpf') if isinstance(pedido, dict) else None
        if not isinstance(cpf, str) or not re.fullmatch(r'[0-9]{11}', cpf):
            raise ValueError('pedido inválido')
        try:
            conta = consultar(cpf)
        except Exception as erro:
            print(type(erro).__name__, file=sys.stderr, flush=True)
            self.responder(503)
            return
        self.responder(200, conta) if conta else self.responder(404)

    def do_POST(self):
        self.connection.settimeout(2)
        if self.path not in ('/token', '/consulta'):
            self.responder(400)
            return
        if self.path == '/consulta' and not hmac.compare_digest(
                self.headers.get('Authorization', '').encode(), ('Bearer ' + TOKEN).encode()):
            self.responder(401)
            return
        try:
            corpo = self.ler_corpo()
            if self.path == '/token':
                self.emitir_token(corpo)
            else:
                self.consultar_conta(corpo)
        except (ValueError, UnicodeError, TimeoutError):
            self.close_connection = True
            self.responder(400)


class Servidor(ThreadingHTTPServer):
    def handle_error(self, request, client_address):
        print(type(sys.exc_info()[1]).__name__, file=sys.stderr, flush=True)


if __name__ == '__main__':
    endereco = os.environ.get('CONSULTA_ENDERECO', '127.0.0.1')
    porta = int(os.environ.get('CONSULTA_PORTA', '8091'))
    Servidor((endereco, porta), Servico).serve_forever()
