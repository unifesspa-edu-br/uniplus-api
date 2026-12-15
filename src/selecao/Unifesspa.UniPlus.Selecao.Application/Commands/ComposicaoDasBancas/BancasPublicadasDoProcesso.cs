namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

/// <summary>A versão publicada vigente do processo e as bancas que ela declara, achadas pelo identificador.</summary>
internal sealed record BancasPublicadas(Guid VersaoConfiguracaoId, IReadOnlyDictionary<Guid, BancaResolvida> Bancas)
{
    internal BancaResolvida? Da(Guid bancaId) => Bancas.GetValueOrDefault(bancaId);
}

/// <summary>Lê, uma vez, a versão publicada vigente do processo e as bancas declaradas nela.</summary>
internal static class BancasPublicadasDoProcesso
{
    /// <summary>As bancas publicadas, ou nulo quando o processo não tem versão publicada vigente.</summary>
    internal static async Task<Result<BancasPublicadas?>> LerAsync(IProcessoSeletivoRepository processos,
        IRegistroCodecsEnvelope codecs, Guid processoId, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versao = await processos.ObterVersaoAtualAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (versao is null) { return Result<BancasPublicadas?>.Success(null); }
        Result<EnvelopeReidratado> envelope = codecs.Reidratar(versao);
        return envelope.IsFailure
            ? Result<BancasPublicadas?>.Failure(envelope.Error!)
            : Result<BancasPublicadas?>.Success(new(versao.Id, BancasResolvidasDaConfiguracao.Das(envelope.Value!.Configuracao)));
    }
}
