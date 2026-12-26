namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// Resume as chamadas que encaminharam convocações à banca. A forma da sessão e os motivos da falta são os da versão que a chamada segue,
/// e não os da vigente.
/// </summary>
public sealed class ResumoDasSessoes(ICadastrosDaBancaReader cadastros, LeituraDasRegrasDaChamada chamadas, ConfiguracaoVigenteDoProcesso configuracoes,
    MotivosDaFaltaNaChamada motivos)
{
    internal async Task<ResumoDasSessoesDto> ResumirAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        OrigemDosCadastros[] origens = [.. (await cadastros.ListarOrigensAsync(new CadastrosVisiveis(bancaId), cancellationToken).ConfigureAwait(false))
            .DistinctBy(static origem => origem.ChamadaId)
            .OrderBy(static origem => origem.NumeroDaChamada.Valor).ThenBy(static origem => origem.ChamadaId)];
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(
            configuracoes, processoId, origens.Select(static origem => origem.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, PrimeiroDiaPermitido> primeirosDias = await chamadas.PrimeirosDiasAsync(
            processoId, origens.Select(static origem => origem.ChamadaId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>> daFalta = await motivos
            .LerAsync(processoId, bancaId, versoes, cancellationToken).ConfigureAwait(false);
        return new([.. origens.Select(origem => new ChamadaDaAgendaDto(origem.ChamadaId, origem.NumeroDaChamada.Valor,
            Forma(versoes[origem.VersaoConfiguracaoId], bancaId), primeirosDias[origem.ChamadaId].Dia, Motivos(daFalta[origem.VersaoConfiguracaoId])))]);
    }

    private static IReadOnlyList<MotivoDaFaltaDto> Motivos(IReadOnlyList<MotivoParaDecidirDto> daFalta) =>
        [.. daFalta.Select(static motivo => new MotivoDaFaltaDto(motivo.MotivoDeDecisaoId, motivo.Codigo, motivo.Descricao))];

    private static CodigoComRotulo<FormaDaSessao>? Forma(ConfiguracaoVigente versao, Guid bancaId) =>
        BancaComSessoes.FormaDeclarada(versao.Configuracao, bancaId) is { } forma ? CodigoComRotulo<FormaDaSessao>.De(forma) : null;
}
