namespace Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;

internal sealed record CondicoesDoAto(HomologacaoResolvida? Homologacao, IReadOnlyList<FieldError> Recusas,
    ConfiguracaoVigente? Versao = null, Guid ProcessoId = default, FiltroDeModalidades? FiltroDaBanca = null);

internal sealed class ConferenciaDasCondicoesDoAto(
    ConfiguracaoVigenteDoProcesso configuracoes,
    ResolvedorDaOcorrenciaDaHomologacao resolvedor,
    IMotivoDeDecisaoDoProcessoRepository motivos,
    IFasesIniciadasDoProcesso fasesIniciadas,
    IVerificadorDeAcesso verificador)
{
    internal async Task<CondicoesDoAto> ConferirAsync(PedidoDaDecisao pedido, AtoAutorizadoDaBanca ato, Guid processoId, DateTimeOffset instante, CancellationToken ct)
    {
        List<FieldError> recusas = [];
        ConfiguracaoVigente? versao = await ConferirVersaoAsync(ato, processoId, instante, recusas, ct).ConfigureAwait(false);
        HomologacaoResolvida? homologacao = null;
        if (versao is not null)
        {
            homologacao = await ConferirOcorrenciaAsync(ato, processoId, versao, recusas, ct).ConfigureAwait(false);
            await ConferirMotivoAsync(pedido, ato, processoId, versao, recusas, ct).ConfigureAwait(false);
            ConferirPublicacao(homologacao, recusas);
            await ConferirFaseAnteriorAsync(ato, processoId, instante, recusas, ct).ConfigureAwait(false);
        }
        await ConferirDesignacaoAsync(ato, processoId, recusas, ct).ConfigureAwait(false);
        return new(homologacao, recusas, versao, processoId, FiltroDaBanca(versao, ato));
    }

    private static FiltroDeModalidades? FiltroDaBanca(ConfiguracaoVigente? versao, AtoAutorizadoDaBanca ato) =>
        versao is not null && BancasResolvidasDaConfiguracao.Das(versao.Configuracao).TryGetValue(ato.Vinculos.BancaId, out BancaResolvida? banca)
            ? banca.Filtro : null;

    private async Task<ConfiguracaoVigente?> ConferirVersaoAsync(AtoAutorizadoDaBanca ato, Guid processoId, DateTimeOffset instante, List<FieldError> recusas, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerAsync(processoId, instante, ct).ConfigureAwait(false);
        if (lida.IsSuccess && lida.Value!.VersaoConfiguracaoId == ato.VersaoConfiguracaoId) return lida.Value;
        recusas.Add(new(null, AtoAutorizadoDaBanca.ConfiguracaoMudou));
        return null;
    }

    private async Task<HomologacaoResolvida?> ConferirOcorrenciaAsync(AtoAutorizadoDaBanca ato, Guid processoId, ConfiguracaoVigente versao, List<FieldError> recusas, CancellationToken ct)
    {
        Result<HomologacaoResolvida> resultado = await resolvedor.ResolverDaFaseAsync(processoId, ato.TipoFaseOrigemId, versao.NumeroDaVersao, ct).ConfigureAwait(false);
        if (resultado.IsSuccess) return resultado.Value;
        DomainError erro = resultado.Error!;
        if (erro.Code is HomologacaoDasInscricoesErrorCodes.FaseSemRegra or HomologacaoDasInscricoesErrorCodes.ItemNaoCorrespondeAoResultado or HomologacaoDasInscricoesErrorCodes.CicloNaoVigente)
            throw new InvalidOperationException("A ocorrência da homologação é inconsistente.");
        recusas.Add(new(null, erro));
        return null;
    }

    private async Task ConferirMotivoAsync(PedidoDaDecisao pedido, AtoAutorizadoDaBanca ato, Guid processoId, ConfiguracaoVigente versao, List<FieldError> recusas, CancellationToken ct)
    {
        if (pedido.MotivoId == Guid.Empty)
        {
            recusas.Add(RecusaMotivo(ParecerDaInscricaoErrorCodes.MotivoNaoInformado, "Informe o motivo do parecer."));
            return;
        }
        IReadOnlyList<MotivoDeDecisaoDoProcesso>? escolhas = await motivos.ListarDaVersaoPublicadaAsync(processoId, versao.NumeroDaVersao, ct).ConfigureAwait(false);
        MotivoDeDecisaoDoProcesso? escolhido = escolhas?.FirstOrDefault(m => m.MotivoDeDecisaoOrigemId == pedido.MotivoId &&
            m.Tipo == TipoMotivoDeDecisao.HomologacaoDasInscricoes && m.Lugar == LugarDaDecisao.DaFase(ato.TipoFaseOrigemId));
        if (escolhido is null) recusas.Add(RecusaMotivo(ParecerDaInscricaoErrorCodes.MotivoNaoAceito, "O motivo informado não pode ser usado nesta fase."));
        else if (pedido.Resultado is { } resultado && escolhido.Sentido != DecisaoDaBanca.SentidoDoMotivoDe(resultado))
            recusas.Add(RecusaMotivo(ParecerDaInscricaoErrorCodes.MotivoComSentidoIncompativel, "O motivo escolhido não combina com o resultado informado."));
    }

    private static FieldError RecusaMotivo(string codigo, string mensagem) => new("motivoId", new DomainError(codigo, mensagem));

    private static void ConferirPublicacao(HomologacaoResolvida? homologacao, List<FieldError> recusas)
    {
        if (homologacao?.Ciclo.EstaPublicado == true)
            recusas.Add(new(null, new DomainError(ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, "O resultado desta etapa já foi publicado e não aceita novo parecer.")));
    }

    private async Task ConferirFaseAnteriorAsync(AtoAutorizadoDaBanca ato, Guid processoId, DateTimeOffset instante, List<FieldError> recusas, CancellationToken ct)
    {
        InicioDasFases inicio = await fasesIniciadas.ObterInicioAsync(processoId, instante, ct).ConfigureAwait(false);
        Result<DateTimeOffset> resultado = ErrosDeParecerDaInscricao.ConverterInicioPorRegistro(inicio.PodeIniciarPorRegistro(ato.TipoFaseOrigemId, instante));
        if (resultado.IsFailure) recusas.Add(new(null, resultado.Error!));
    }

    private async Task ConferirDesignacaoAsync(AtoAutorizadoDaBanca ato, Guid processoId, List<FieldError> recusas, CancellationToken ct)
    {
        if (!await DesignacaoSobTrava.ConferirAsync(verificador, ato, processoId, ct).ConfigureAwait(false))
            recusas.Add(new(null, AtoAutorizadoDaBanca.DesignacaoMudou));
    }
}
