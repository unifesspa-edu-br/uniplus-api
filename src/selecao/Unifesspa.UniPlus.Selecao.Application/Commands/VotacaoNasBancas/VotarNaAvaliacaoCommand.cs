namespace Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a pessoa escreveu no voto.</summary>
/// <param name="Sentido">O código do sentido.</param>
/// <param name="Observacao">O que ela quis registrar junto do voto.</param>
/// <param name="Marcacoes">As respostas da lista de conferência.</param>
public sealed record VotoDoPedido(string? Sentido, string? Observacao, IReadOnlyList<MarcacaoInformada> Marcacoes)
{
    public override string ToString() => nameof(VotoDoPedido);
}

/// <summary>Vota, ou muda o voto, sobre um cadastro da banca que decide por votação.</summary>
public sealed record VotarNaAvaliacaoCommand(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, Guid AvaliacaoId,
    PrecondicaoIfMatch Precondicao, int NumeroDaVotacao, VotoDoPedido Voto) : ICommand<Result<VotoDaVotacaoRegistradoDto>>
{
    // O voto é dado protegido: a impressão padrão do comando o levaria aos logs.
    public override string ToString() => nameof(VotarNaAvaliacaoCommand);
}
