namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// As análises da fase e das etapas dela em que a unidade define o modo de distribuição das pessoas entre as bancas, só das unidades em
/// que quem consulta tem a permissão.
/// </summary>
/// <param name="Analises">As análises da fase e, em seguida, as de cada etapa dela; vazia quando a fase não é organizada em chamadas.</param>
public sealed record AnalisesComBancasDto(IReadOnlyList<AnaliseComBancasDto> Analises);

/// <summary>Uma análise e as bancas que a fazem: cada pessoa vai a uma só delas.</summary>
/// <param name="PodeAlterar">Se quem consulta pode definir o modo desta análise; não vale como decisão, porque a definição confere o acesso de novo.</param>
/// <param name="BancaDeclaradaId">A primeira banca que o edital declara para a análise, que a identifica nas demais rotas.</param>
/// <param name="EtapaId">A etapa em que a análise acontece; nula quando ela acontece na própria fase.</param>
/// <param name="Rotulo">O nome do tipo de banca como o edital o publicou.</param>
/// <param name="Tipo">O tipo das bancas da análise.</param>
/// <param name="Modalidades">Os códigos das modalidades que as bancas atendem; vazia quando o edital não as declara.</param>
/// <param name="Bancas">As bancas da análise, na ordem do edital.</param>
/// <param name="FormaDeEncaminhamento">O modo de distribuição das pessoas que vale agora.</param>
public sealed record AnaliseComBancasDto(
    bool PodeAlterar,
    Guid BancaDeclaradaId,
    Guid? EtapaId,
    string Rotulo,
    CodigoComRotulo<TipoDeBanca> Tipo,
    IReadOnlyList<string> Modalidades,
    IReadOnlyList<BancaDaAnaliseDto> Bancas,
    FormaDeEncaminhamentoDaAnaliseDto FormaDeEncaminhamento);

/// <summary>Uma banca da análise.</summary>
/// <param name="BancaId">A banca que o edital declara.</param>
/// <param name="Numero">A posição da banca entre as da mesma análise, a partir de 1.</param>
/// <param name="ProntaParaReceber">
/// Se a banca tem agora a composição que o edital em vigor exige. É só aviso: a indicação confere de novo, pelo edital que a chamada segue.
/// </param>
/// <param name="Integrantes">
/// Quem está em exercício agora: a presidência, a vice-presidência, se houver, e os demais, em ordem alfabética; vazia quando a banca não
/// tem ninguém designado.
/// </param>
public sealed record BancaDaAnaliseDto(Guid BancaId, int Numero, bool ProntaParaReceber, IReadOnlyList<IntegranteDaBancaDto> Integrantes);

/// <summary>Quem está em exercício na banca.</summary>
/// <param name="Nome">O nome gravado na designação; nulo quando não foi informado.</param>
/// <param name="Funcao">A função exercida agora; a consulta da composição traz a função designada.</param>
public sealed record IntegranteDaBancaDto(string? Nome, CodigoComRotulo<FuncaoNaBanca> Funcao);

/// <summary>O modo de distribuição das pessoas que vale agora para uma análise da lista.</summary>
/// <param name="Forma">O modo que vale; manual enquanto a unidade não definir.</param>
/// <param name="Definida">Se a unidade já definiu o modo.</param>
/// <param name="Etag">O valor a enviar no <c>If-Match</c> ao definir o modo desta análise.</param>
/// <param name="Aviso">O que acontece enquanto a unidade não define o modo; nulo quando ela já definiu.</param>
public sealed record FormaDeEncaminhamentoDaAnaliseDto(
    CodigoComRotulo<FormaDeEncaminhamento> Forma, bool Definida, string Etag, string? Aviso);
