namespace Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

/// <summary>Como está, para a banca, um resultado da classificação que a fase publica.</summary>
/// <param name="ProdutoId">O item do edital.</param>
/// <param name="Situacao">Sem conferir de novo os dados das inscrições.</param>
/// <param name="Calculo">O cálculo mais recente; nulo quando não há.</param>
/// <param name="AceitaParecer">A mesma conferência do registro do parecer.</param>
/// <param name="MotivoDeNaoAceitar">O erro que o registro do parecer daria; nulo quando aceita e quando não há cálculo.</param>
/// <param name="AceitaApontamento">Se a banca pode apontar erro no cálculo. O que parou num empate aceita apontamento e não aceita parecer.</param>
/// <param name="MotivoDeNaoAceitarApontamento">O erro que o registro do apontamento daria; nulo quando aceita e quando não há cálculo.</param>
/// <param name="Totais">Só das inscrições que a banca alcança; nulo quando não há cálculo.</param>
/// <param name="GruposDeCausas">As pessoas eliminadas, reunidas pelas mesmas causas, do maior grupo ao menor.</param>
/// <param name="Motivos">Os que o edital em vigor oferece neste resultado.</param>
public sealed record SituacaoDosPareceresDto(
    Guid ProdutoId,
    string Nome,
    CodigoComRotulo<SituacaoDaClassificacaoDoItem> Situacao,
    CalculoAvaliadoDto? Calculo,
    bool ResultadoPublicado,
    bool AceitaParecer,
    MotivoDeNaoAceitarParecerDto? MotivoDeNaoAceitar,
    bool AceitaApontamento,
    MotivoDeNaoAceitarApontamentoDto? MotivoDeNaoAceitarApontamento,
    TotaisDosPareceresDto? Totais,
    IReadOnlyList<GrupoDeCausasDto> GruposDeCausas,
    IReadOnlyList<MotivoDoParecerDto> Motivos);

/// <summary>O cálculo que a banca avalia.</summary>
public sealed record CalculoAvaliadoDto(Guid Id, int NumeroDoCalculo, DateTimeOffset CalculadoEm);

/// <summary>O erro que o registro do parecer daria.</summary>
public sealed record MotivoDeNaoAceitarParecerDto(string Codigo, string Mensagem);

/// <summary>O erro que o registro do apontamento daria.</summary>
public sealed record MotivoDeNaoAceitarApontamentoDto(string Codigo, string Mensagem);

/// <summary>Quantas inscrições há em cada situação; as três últimas somam a primeira.</summary>
public sealed record TotaisDosPareceresDto(int Inscricoes, int ComParecerQueVale, int SemParecer, int ParecerDeixouDeValer);

/// <summary>As pessoas eliminadas pelas mesmas causas.</summary>
/// <param name="Grupo">O valor do filtro por causas.</param>
/// <param name="Pendentes">As que ainda precisam de parecer.</param>
public sealed record GrupoDeCausasDto(string Grupo, IReadOnlyList<CausaDaEliminacaoDto> Causas, int Inscricoes, int Pendentes);
