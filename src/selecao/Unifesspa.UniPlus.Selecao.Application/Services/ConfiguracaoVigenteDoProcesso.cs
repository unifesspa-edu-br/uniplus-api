namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A versão da configuração lida e sua configuração publicada.</summary>
/// <param name="VersaoConfiguracaoId">Identificador da versão de configuração lida.</param>
/// <param name="NumeroDaVersao">Número da versão lida.</param>
/// <param name="Configuracao">A configuração congelada na versão.</param>
/// <param name="Dados">Dados do edital congelados na versão.</param>
/// <param name="TiposDeAto">A classificação, congelada na versão, de cada tipo de ato que o cronograma declara, por código.</param>
/// <param name="DadosDerivados">Os dados que o sistema calcula, por código, como a versão os congelou.</param>
/// <param name="Lida">A versão inteira como foi lida, para quem monta o contexto de avaliação dos formulários dela.</param>
internal sealed record ConfiguracaoVigente(
    Guid VersaoConfiguracaoId,
    int NumeroDaVersao,
    ConfiguracaoPublicada Configuracao,
    DadosEdital Dados,
    IReadOnlyDictionary<string, TipoDeAtoCongelado> TiposDeAto,
    IReadOnlyDictionary<string, DadoDerivadoCongelado> DadosDerivados,
    EnvelopeReidratado Lida)
{
    /// <summary>O calendário de dias úteis copiado para a versão; nulo quando ela não o tem.</summary>
    internal CalendarioDiasUteisCongelado? Calendario => Lida.DadosDeCatalogo.CalendarioDiasUteis;
}

/// <summary>
/// Lê a configuração congelada que vigora no processo: é onde o produto do edital tem o <c>Id</c> que
/// o ato cumpre, e a configuração em rascunho não entra — a retificação em curso só passa a valer
/// quando publicada.
/// </summary>
public sealed class ConfiguracaoVigenteDoProcesso(
    IProcessoSeletivoRepository processoSeletivoRepository,
    IRegistroCodecsEnvelope registroCodecs)
{
    internal async Task<Result<ConfiguracaoVigente>> LerAsync(
        Guid processoSeletivoId,
        DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versao = await processoSeletivoRepository
            .ObterVersaoVigenteAsync(processoSeletivoId, instante, cancellationToken)
            .ConfigureAwait(false);
        if (versao is null)
        {
            return await SemVersaoVigenteAsync(processoSeletivoId, instante, cancellationToken)
                .ConfigureAwait(false);
        }

        return Reidratar(versao);
    }

    /// <summary>A configuração que vigora no instante e a fase dela; a fase que ela não tem é o processo não encontrado.</summary>
    internal async Task<Result<(ConfiguracaoVigente Vigente, FaseCronograma Fase)>> LerFaseAsync(
        Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await LerAsync(processoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result<(ConfiguracaoVigente, FaseCronograma)>.ValidationFailure(vigente.Errors);
        }

        FaseCronograma? fase = vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(item => item.Id == faseId);
        return fase is null
            ? Result<(ConfiguracaoVigente, FaseCronograma)>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Result<(ConfiguracaoVigente, FaseCronograma)>.Success((vigente.Value!, fase));
    }

    /// <summary>
    /// Se a leitura falhou porque o processo não existe ou não tem versão vigente. Qualquer outra falha é de uma versão que existe
    /// e não pôde ser lida, e quem lê não a trata como ausência.
    /// </summary>
    internal static bool EhAusencia(DomainError erro) =>
        erro.Code.EndsWith(".VigenteAusente", StringComparison.Ordinal)
        || string.Equals(erro.Code, AcessoAoProcesso.NaoEncontrado().Code, StringComparison.Ordinal);

    /// <summary>A exceção de quem não tem como responder sem a versão vigente, que existe e não pôde ser lida.</summary>
    internal static InvalidOperationException FalhaDeLeitura(DomainError erro) =>
        new($"A configuração vigente do processo existe e não pôde ser lida ({erro.Code}).");

    internal async Task<Result<ConfiguracaoVigente>> LerPorNumeroAsync(
        Guid processoSeletivoId, int numeroDaVersao, CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> versao = await SelecaoDaVersaoPorNumero
            .ObterAsync(processoSeletivoId, numeroDaVersao, processoSeletivoRepository, cancellationToken).ConfigureAwait(false);
        return versao.IsFailure ? Result<ConfiguracaoVigente>.Failure(versao.Error!) : Reidratar(versao.Value!);
    }

    /// <summary>
    /// A configuração congelada na versão informada, desde que a versão seja do processo; a versão de outro processo, ou
    /// que não existe, é o processo não encontrado. Vale para qualquer versão publicada, vigente ou não.
    /// </summary>
    internal async Task<Result<ConfiguracaoVigente>> LerDaVersaoAsync(
        Guid processoSeletivoId,
        Guid versaoConfiguracaoId,
        CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versao = await processoSeletivoRepository
            .ObterVersaoDoProcessoAsync(processoSeletivoId, versaoConfiguracaoId, cancellationToken)
            .ConfigureAwait(false);

        return versao is null
            ? Result<ConfiguracaoVigente>.Failure(AcessoAoProcesso.NaoEncontrado())
            : Reidratar(versao);
    }

    private Result<ConfiguracaoVigente> Reidratar(VersaoConfiguracao versao)
    {
        if (!registroCodecs.LeAVersao(versao.SchemaVersion))
        {
            return Result<ConfiguracaoVigente>.Failure(new DomainError(
                ErrosCodecEnvelope.VersaoDesconhecida,
                "A versão do envelope congelado não está entre as capacidades de leitura reconhecidas pelo codec vivo."));
        }

        Result<EnvelopeReidratado> reidratado = registroCodecs.Reidratar(versao);
        return reidratado.IsFailure
            ? Result<ConfiguracaoVigente>.Failure(reidratado.Error!)
            : Result<ConfiguracaoVigente>.Success(Vigente(versao, reidratado.Value!));
    }

    private static ConfiguracaoVigente Vigente(VersaoConfiguracao versao, EnvelopeReidratado reidratado) =>
        new(versao.Id, versao.NumeroVersao, reidratado.Configuracao, reidratado.Dados,
            reidratado.DadosDeCatalogo.TiposDeAtoCongelados!, reidratado.DadosDeCatalogo.DadosDerivadosCongelados!, reidratado);

    // Só quando não há versão vigente se distingue 404 de 422: o caminho comum não paga essa consulta.
    private async Task<Result<ConfiguracaoVigente>> SemVersaoVigenteAsync(
        Guid processoSeletivoId,
        DateTimeOffset instante,
        CancellationToken cancellationToken)
    {
        bool existe = await processoSeletivoRepository.ExisteAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        return Result<ConfiguracaoVigente>.Failure(existe
            ? new DomainError("Snapshot.VigenteAusente", $"Nenhuma publicação vigente para o instante {instante:O}.")
            : AcessoAoProcesso.NaoEncontrado());
    }
}
