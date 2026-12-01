namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Services;

using Unifesspa.UniPlus.Kernel.Results;

public sealed class DescricaoDosRascunhos
{
    private const string DescricaoPadrao = "Inscrições ainda não enviadas";
    private readonly IProcessoSeletivoRepository _processos;
    private readonly IRegistroCodecsEnvelope _codecs;

    public DescricaoDosRascunhos(
        IProcessoSeletivoRepository processos,
        IRegistroCodecsEnvelope codecs)
    {
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(codecs);
        _processos = processos;
        _codecs = codecs;
    }

    public async Task<Result<string>> ObterAsync(
        Guid processoSeletivoId,
        bool estaEmRascunho,
        DateTimeOffset consultadoEm,
        CancellationToken cancellationToken)
    {
        if (estaEmRascunho)
            return Result<string>.Success(DescricaoPadrao);

        VersaoConfiguracao? versao = await _processos.ObterVersaoAtualAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return versao is null ? Result<string>.Success(DescricaoPadrao) : DescricaoDaVersao(versao, consultadoEm);
    }

    private Result<string> DescricaoDaVersao(VersaoConfiguracao versao, DateTimeOffset consultadoEm)
    {
        Result<JanelaDaInscricao> janela = PeriodoDaInscricaoResolver.JanelaDa(versao, _codecs);
        if (janela.IsFailure)
            return DescricaoDeJanelaAusente(janela.Error!);

        string descricao = consultadoEm < janela.Value!.Inicio
            ? DescricaoPadrao
            : consultadoEm <= janela.Value.Fim ? "Em preenchimento" : "Não enviados";
        return Result<string>.Success(descricao);
    }

    private static Result<string> DescricaoDeJanelaAusente(DomainError erro) =>
        erro.Code == InscricaoErrorCodes.ProcessoSemInscricao
            ? Result<string>.Success(DescricaoPadrao)
            : Result<string>.Failure(erro);
}
