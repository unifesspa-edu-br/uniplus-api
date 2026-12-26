namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Enums;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

/// <summary>Monta o formulário de uma convocação com o que a pessoa já guardou e os documentos que as respostas exigem.</summary>
public sealed class AberturaDoFormularioDaConvocacao(
    IPreenchimentoDaConvocacaoRepository preenchimentos,
    IRegistroCodecsEnvelope registroCodecs,
    IEnderecoNoAcervoPublico acervo,
    ArquivosDoFormularioDaConvocacao arquivosDoFormulario,
    IComprovanteDaInscricaoRepository comprovantes,
    AvaliacaoDoFormularioDaConvocacao avaliacaoDoFormulario,
    PedidosEntreguesDaConvocacao entregues)
{
    private static readonly CodigoComRotulo<SituacaoDoPrazoDeEnvio> PrazoAberto = CodigoComRotulo<SituacaoDoPrazoDeEnvio>.De(SituacaoDoPrazoDeEnvio.Aberto);

    public async Task<Result<FormularioDaConvocacaoDto>> AbrirAsync(
        FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        Result<ArquivosLidosDaConvocacao> lidos = await arquivosDoFormulario.CarregarAsync(pedido, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<FormularioDaConvocacaoDto>.ValidationFailure(lidos.Errors)
            : await AbrirComArquivosAsync(pedido, lidos.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<FormularioDaConvocacaoDto>> AbrirComArquivosAsync(
        FormularioDeUmaConvocacao pedido, ArquivosLidosDaConvocacao lidos, CancellationToken cancellationToken)
    {
        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(pedido.Inscricao.Id,
            [pedido.Pedido.Formulario.Codigo.Valor], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        RespostasEmPreenchimento emPreenchimento = RespostasEmPreenchimento.Guardadas(guardado) with
        {
            Apresentacoes = lidos.Arquivos.ApresentacoesVerificadas(),
        };
        Result<AvaliacaoDaConvocacao> avaliacao = await avaliacaoDoFormulario
            .AvaliarAsync(pedido, emPreenchimento, lidos.Envio, cancellationToken).ConfigureAwait(false);
        return avaliacao.IsFailure
            ? Result<FormularioDaConvocacaoDto>.Failure(avaliacao.Error!)
            : Montar(pedido, guardado, avaliacao.Value!, lidos.Arquivos,
                await ResumoAsync(pedido, lidos, cancellationToken).ConfigureAwait(false));
    }

    private async Task<FormularioDaConvocacaoResumoDto> ResumoAsync(
        FormularioDeUmaConvocacao pedido, ArquivosLidosDaConvocacao lidos, CancellationToken cancellationToken)
    {
        EntregaDaPreAnalise entrega = await entregues
            .LerAsync(pedido.Inscricao.Id, pedido.Convocacao, lidos.Envio.Instante, cancellationToken).ConfigureAwait(false);
        EnviosNoResumo envios = new(
            lidos.Preenchimento.Situacoes,
            await comprovantes.ContarComprovantesDasConvocacoesAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false),
            lidos.Arquivos.FormulariosComArquivoAlterado())
        {
            Pedidos = entrega.PorFormulario(),
        };
        return ResumoDoFormularioDaConvocacao.De(pedido.Convocacao.Convocacao.Id, pedido.Pedido, envios, lidos.Envio);
    }

    private Result<FormularioDaConvocacaoDto> Montar(
        FormularioDeUmaConvocacao pedido, PreenchimentoDoCandidato guardado, AvaliacaoDaConvocacao avaliacao,
        ArquivosDaInscricao arquivos, FormularioDaConvocacaoResumoDto resumo)
    {
        Result<FormularioApresentadoDoProcessoDto?> apresentado = ProjecaoDoFormularioDaVersao.Projetar(
            pedido.Convocacao.Versao.Congelada, pedido.Pedido.Formulario.Codigo, registroCodecs, acervoDaComprovacao: null);
        Result<DocumentosDaInscricaoDto> documentos = DocumentosDaConvocacao.Projetar(pedido, avaliacao, acervo, arquivos);
        if (apresentado.IsFailure || documentos.IsFailure)
        {
            return Result<FormularioDaConvocacaoDto>.Failure((apresentado.IsFailure ? apresentado.Error : documentos.Error)!);
        }

        return Result<FormularioDaConvocacaoDto>.Success(new FormularioDaConvocacaoDto(
            apresentado.Value!, resumo, guardado.Respostas, Pessoas(guardado), Aceites(guardado),
            DadosConhecidos(pedido, avaliacao), documentos.Value!, ConfirmacaoDoEmail: null, pedido.Revisao.ETag,
            pedido.Vinculo.ParaResposta(prazoAberto: resumo.SituacaoDoPrazo == PrazoAberto)));
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> Pessoas(PreenchimentoDoCandidato guardado) =>
        guardado.Grupos.ToDictionary(static g => g.Key,
            static g => (IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>)[.. g.Value.Select(static o => new OcorrenciaDeGrupoInscricaoInput(o.Id, o.Respostas))],
            StringComparer.Ordinal);

    private static List<AceiteDeTermoInput> Aceites(PreenchimentoDoCandidato guardado) =>
        [.. guardado.Aceites.Select(static a => new AceiteDeTermoInput(a.FormularioCodigo, a.Codigo, a.VersaoId, a.HashVersao))];

    private static Dictionary<string, JsonElement> DadosConhecidos(FormularioDeUmaConvocacao pedido, AvaliacaoDaConvocacao avaliacao)
    {
        ConfiguracaoAvaliavel configuracao = avaliacao.Contexto.Configuracao;
        RecorteDoFormulario recorte = RecorteDoFormulario.De(
            configuracao.Definicao, pedido.Pedido.Formulario.Codigo.Valor, avaliacao.Contexto.Ofertas);
        IReadOnlyDictionary<string, DadoResolvido> resolvidos = avaliacao.Resultado.Formulario.Dados;
        return recorte.Pressupostos
            .Where(dado => resolvidos.TryGetValue(dado, out DadoResolvido? resolvido) && resolvido.Valor is not null)
            .ToDictionary(static dado => dado, dado => resolvidos[dado].Valor!.Value, StringComparer.Ordinal);
    }
}
