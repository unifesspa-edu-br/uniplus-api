namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê os motivos com que a banca registra a falta: os desfavoráveis que a versão do edital que a chamada segue deu à etapa da banca.
/// </summary>
public sealed class MotivosDaFaltaNaChamada(ConfiguracaoVigenteDoProcesso configuracoes, IMotivoDeDecisaoDoProcessoRepository motivos)
{
    /// <summary>Os motivos de cada versão, por identificador dela, cada uma lida uma só vez.</summary>
    internal async Task<IReadOnlyDictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>>> LerAsync(
        Guid processoId, Guid bancaId, IEnumerable<Guid> versaoIds, CancellationToken cancellationToken) =>
        await LerAsync(processoId, bancaId, await ConfiguracaoDaBancaDoAto
            .VersoesDasChamadasAsync(configuracoes, processoId, versaoIds, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    /// <summary>Os motivos de cada versão já lida, por identificador dela.</summary>
    internal async Task<IReadOnlyDictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>>> LerAsync(
        Guid processoId, Guid bancaId, IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes, CancellationToken cancellationToken)
    {
        Dictionary<Guid, IReadOnlyList<MotivoParaDecidirDto>> lidos = [];
        foreach ((Guid versaoId, ConfiguracaoVigente versao) in versoes)
        {
            BancaDaEtapa? banca = BancaComSessoes.NaConfiguracao(versao.Configuracao, bancaId);
            IReadOnlyList<MotivoParaDecidirDto> daBanca = banca is null ? [] : await MotivosDaBancaNaVersao
                .LerAsync(motivos, processoId, versao.NumeroDaVersao, banca, cancellationToken).ConfigureAwait(false);
            lidos[versaoId] = [.. daBanca.Where(static motivo => motivo.Sentido.Codigo == SentidoDoMotivo.Desfavoravel.Codigo())];
        }

        return lidos;
    }
}
