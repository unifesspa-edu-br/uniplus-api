namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Resolve, na configuração vigente do processo, o ato da banca de etapa que marca sessões com as pessoas convocadas.</summary>
public sealed class ResolvedorDoAtoDaAgendaDasBancas(
    ConfiguracaoVigenteDoProcesso vigentes, ICadastrosDaBancaReader cadastros, TimeProvider relogio)
{
    /// <summary>O ato da banca, ou nulo quando o processo ou a banca não existe nesse lugar ou a banca não recebe pessoas convocadas.</summary>
    /// <exception cref="InvalidOperationException">A configuração vigente existe e não pôde ser lida.</exception>
    public async Task<AtoAutorizadoDaBanca?> ResolverAsync(
        Guid processoId, Guid faseId, Guid etapaId, Guid bancaId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return vigente.IsSuccess
            ? AtoAutorizadoDaBanca.DaAgendaDasBancas(vigente.Value!, faseId, etapaId, bancaId)
            : ResolvedorDoAtoDaBancaDoInep.AusenciaOuFalhaDeLeitura(vigente.Error!);
    }

    /// <summary>
    /// As bancas do processo que marcam sessões, pela forma declarada na versão vigente ou na versão que alguma chamada segue; nenhuma,
    /// quando não há versão vigente.
    /// </summary>
    /// <exception cref="InvalidOperationException">A versão que uma chamada segue não pôde ser lida.</exception>
    internal async Task<Result<IReadOnlyList<ContextoDaBanca>>> ContextosAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<ContextoDaBanca>> recebem = ContextoDaBanca.Dos(vigente, AtoAutorizadoDaBanca.ContextosDaAgendaDasBancas);
        if (recebem.IsFailure) return recebem;
        List<ContextoDaBanca> marcam = [];
        foreach (ContextoDaBanca contexto in recebem.Value!)
        {
            Guid bancaId = contexto.Ato.Vinculos.BancaId;
            if (await MarcaSessoesAsync(vigente.Value!.Configuracao, processoId, bancaId, cancellationToken).ConfigureAwait(false)) marcam.Add(contexto);
        }

        return Result<IReadOnlyList<ContextoDaBanca>>.Success(marcam);
    }

    // A retificação pode retirar a forma, e a chamada anterior continua a marcar sessões pela versão que ela segue.
    private async Task<bool> MarcaSessoesAsync(
        ConfiguracaoPublicada vigente, Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        if (BancaComSessoes.FormaDeclarada(vigente, bancaId) is not null) return true;
        IReadOnlyList<Guid> dasChamadas = await cadastros.ListarVersoesDasChamadasAsync(bancaId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto
            .VersoesDasChamadasAsync(vigentes, processoId, dasChamadas, cancellationToken).ConfigureAwait(false);
        return versoes.Values.Any(versao => BancaComSessoes.FormaDeclarada(versao.Configuracao, bancaId) is not null);
    }
}
