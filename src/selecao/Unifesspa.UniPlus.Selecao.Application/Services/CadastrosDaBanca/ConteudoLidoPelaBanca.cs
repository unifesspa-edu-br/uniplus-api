namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O cadastro que alguém abriu, com a banca como ela está na versão da configuração que a chamada segue.</summary>
/// <param name="Versao">A versão que a chamada segue; a retificação posterior não a muda.</param>
/// <param name="Banca">A banca nessa versão.</param>
/// <param name="Encaminhamento">A convocação que a banca recebeu.</param>
/// <param name="Recurso">A avaliação da inscrição, sobre a qual se decide o que a pessoa pode ver.</param>
internal sealed record CadastroNaVersao(ConfiguracaoVigente Versao, BancaDaEtapa Banca, EncaminhamentoDaConvocacao Encaminhamento, ResourceContext Recurso);

/// <summary>O que a banca usa para decidir um cadastro.</summary>
internal sealed record ConteudoDoCadastro(IReadOnlyList<MotivoParaDecidirDto> Motivos, IReadOnlyList<ItemAConferirDto> ItensDeConferencia);

/// <summary>Responde, a partir da banca, o que ela lê de um cadastro além do que a lista já mostra.</summary>
public sealed class ConteudoLidoPelaBanca(IMotivoDeDecisaoDoProcessoRepository motivos, ItensDeConferenciaDoCadastro itens)
{
    internal async Task<Result<ConteudoDoCadastro>> LerAsync(CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<ItemAConferirDto>> aConferir = await itens.ListarAsync(cadastro, cancellationToken).ConfigureAwait(false);
        return aConferir.IsFailure
            ? Result<ConteudoDoCadastro>.Failure(aConferir.Error!)
            : Result<ConteudoDoCadastro>.Success(new(await MotivosAsync(cadastro, cancellationToken).ConfigureAwait(false), aConferir.Value!));
    }

    /// <summary>Os motivos que o edital deu à etapa, só dos tipos de decisão que a banca avalia.</summary>
    private async Task<IReadOnlyList<MotivoParaDecidirDto>> MotivosAsync(CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        IReadOnlyList<MotivoDeDecisaoDoProcesso>? daVersao = await motivos.ListarDaVersaoPublicadaAsync(
            cadastro.Encaminhamento.ProcessoSeletivoId, cadastro.Versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        BancaDaEtapa banca = cadastro.Banca;
        return [.. (daVersao ?? []).Where(motivo => motivo.Lugar.EtapaProcessoId == banca.EtapaProcessoId && banca.Tipo.AvaliaODecisao(motivo.Tipo))
            .OrderBy(static motivo => motivo.Tipo).ThenBy(static motivo => motivo.Codigo.Valor, StringComparer.Ordinal)
            .Select(static motivo => new MotivoParaDecidirDto(motivo.MotivoDeDecisaoOrigemId, CodigoComRotulo<TipoMotivoDeDecisao>.De(motivo.Tipo),
                motivo.Codigo.Valor, motivo.Descricao, CodigoComRotulo<SentidoDoMotivo>.De(motivo.Sentido)))];
    }
}
