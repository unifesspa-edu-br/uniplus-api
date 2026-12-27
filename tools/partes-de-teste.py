#!/usr/bin/env python3
"""Divide os projetos da solução para executar os testes em paralelo."""
import argparse
import json
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
PARTES = {
    'arquitetura-geral': ('Unifesspa.UniPlus.ArchTests',),
    'selecao-aplicacao': ('Unifesspa.UniPlus.Selecao.Application.UnitTests',),
    'selecao-dominio': ('Unifesspa.UniPlus.Selecao.Domain.UnitTests',
                        'Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests'),
    'demais': (),
}


def distribuir(raiz, documento):
    projetos = [elemento.get('Path') for elemento in documento.iter('Project')]
    projetos_de_teste = {caminho for caminho in projetos if caminho.startswith('tests/')}
    testes = {caminho for caminho in projetos_de_teste if caminho.endswith('Tests.csproj')}
    existentes = {caminho.relative_to(raiz).as_posix() for caminho in (raiz / 'tests').rglob('*Tests.csproj')}
    if existentes - testes:
        raise ValueError(f'Projetos de teste ausentes da solução: {sorted(existentes - testes)}')
    if testes - existentes:
        raise ValueError(f'Projetos de teste ausentes no disco: {sorted(testes - existentes)}')
    if len(projetos) != len(set(projetos)):
        raise ValueError('A solução contém projetos repetidos.')
    distribuicao = {}
    for parte, nomes in PARTES.items():
        for nome in nomes:
            encontrados = [caminho for caminho in projetos_de_teste if Path(caminho).stem == nome]
            if len(encontrados) != 1:
                raise ValueError(f'Projeto {nome} da parte {parte} não existe uma única vez na solução.')
            caminho = encontrados[0]
            if caminho in distribuicao:
                raise ValueError(f'Projeto {nome} está em mais de uma parte.')
            distribuicao[caminho] = parte
    distribuicao.update({caminho: 'demais' for caminho in projetos_de_teste - distribuicao.keys()})
    return distribuicao


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('modo', choices=('listar', 'gerar'))
    parser.add_argument('parte', nargs='?', choices=PARTES)
    args = parser.parse_args()
    if (args.modo == 'gerar') != (args.parte is not None):
        parser.error('informe uma parte somente no modo gerar')
    documento = ET.parse(RAIZ / 'UniPlus.slnx')
    distribuicao = distribuir(RAIZ, documento)
    if args.modo == 'listar':
        print(json.dumps(list(PARTES), ensure_ascii=False))
        return
    for pasta in documento.iter():
        for projeto in list(pasta):
            caminho = projeto.get('Path')
            if projeto.tag == 'Project' and caminho in distribuicao and distribuicao[caminho] != args.parte:
                pasta.remove(projeto)
    ET.indent(documento, space='  ')
    documento.write(RAIZ / 'UniPlus.parte.slnx', encoding='unicode', xml_declaration=False)
    print(f'Solução da parte {args.parte} gravada em UniPlus.parte.slnx')


if __name__ == '__main__':
    try:
        main()
    except (ValueError, OSError, ET.ParseError) as erro:
        sys.exit(f'Erro ao dividir testes: {erro}')
