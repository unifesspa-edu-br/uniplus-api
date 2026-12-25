namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Abstractions;

using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>Os documentos que o edital exige diante do que está na tela, sem gravar nada.</summary>
public sealed class PreviaDoFormularioDaConvocacao(
    IPreenchimentoDaConvocacaoRepository preenchimentos, IEnderecoNoAcervoPublico acervo,
    ArquivosDoFormularioDaConvocacao arquivosDoFormulario, AvaliacaoDoFormularioDaConvocacao avaliacaoDoFormulario)
{
    public async Task<Result<DocumentosDaInscricaoDto>> AvaliarAsync(
        FormularioDeUmaConvocacao pedido, AvaliacaoDaConvocacaoRequest recebido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(recebido);

        (Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos, List<FieldError> erros) = LerGrupos(recebido);
        if (erros.Count > 0)
        {
            return Result<DocumentosDaInscricaoDto>.ValidationFailure(erros);
        }

        return await AvaliarNaTelaAsync(pedido, InscricaoRequestMapper.ParaRespostas(recebido.Respostas), grupos, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Result<DocumentosDaInscricaoDto>> AvaliarNaTelaAsync(
        FormularioDeUmaConvocacao pedido, Dictionary<string, JsonElement> respostas,
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos, CancellationToken cancellationToken)
    {
        Result<ArquivosLidosDaConvocacao> lidos = await arquivosDoFormulario.CarregarAsync(pedido, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<DocumentosDaInscricaoDto>.ValidationFailure(lidos.Errors)
            : await AvaliarComArquivosAsync(pedido, lidos.Value!, respostas, grupos, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<DocumentosDaInscricaoDto>> AvaliarComArquivosAsync(
        FormularioDeUmaConvocacao pedido, ArquivosLidosDaConvocacao lidos, Dictionary<string, JsonElement> respostas,
        Dictionary<string, IReadOnlyList<OcorrenciaRespondida>> grupos, CancellationToken cancellationToken)
    {
        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(pedido.Inscricao.Id,
            [pedido.Pedido.Formulario.Codigo.Valor], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        RespostasEmPreenchimento naTela = RespostasEmPreenchimento.NaTela(guardado, respostas, grupos) with
        {
            Apresentacoes = lidos.Arquivos.ApresentacoesVerificadas(),
        };
        Result<AvaliacaoDaConvocacao> avaliacao = await avaliacaoDoFormulario.AvaliarAsync(
            pedido, naTela, lidos.Envio, cancellationToken).ConfigureAwait(false);
        return avaliacao.IsFailure
            ? Result<DocumentosDaInscricaoDto>.Failure(avaliacao.Error!)
            : DocumentosDaConvocacao.Projetar(pedido, avaliacao.Value!, acervo, lidos.Arquivos);
    }

    private static (Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>, List<FieldError>) LerGrupos(AvaliacaoDaConvocacaoRequest recebido) =>
        OcorrenciasRecebidas.Ler(recebido.Grupos?.Select(static g => KeyValuePair.Create(
            g.Key, (IReadOnlyList<OcorrenciaRecebida>?)g.Value?.Select(static o => new OcorrenciaRecebida(o?.Id, o?.Respostas)).ToList())),
            InscricaoErrorCodes.GrupoIdDuplicado);
}
