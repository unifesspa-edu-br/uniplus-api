namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>Monta o formulário de uma convocação com o que a pessoa já guardou e os documentos que as respostas exigem.</summary>
public sealed class AberturaDoFormularioDaConvocacao(
    IPreenchimentoDaConvocacaoRepository preenchimentos,
    IRegistroCodecsEnvelope registroCodecs,
    IEnderecoNoAcervoPublico acervo,
    TimeProvider timeProvider)
{
    public async Task<Result<FormularioDaConvocacaoDto>> AbrirAsync(
        FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);

        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(pedido.Inscricao.Id,
            [pedido.Pedido.Formulario.Codigo.Valor], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        Result<AvaliacaoDaConvocacao> avaliacao = await AvaliacaoDoFormularioDaConvocacao
            .AvaliarAsync(pedido, RespostasEmPreenchimento.Guardadas(guardado), preenchimentos, cancellationToken).ConfigureAwait(false);
        if (avaliacao.IsFailure)
        {
            return Result<FormularioDaConvocacaoDto>.Failure(avaliacao.Error!);
        }

        return Montar(pedido, guardado, avaliacao.Value!, await ResumoAsync(pedido, cancellationToken).ConfigureAwait(false));
    }

    private async Task<FormularioDaConvocacaoResumoDto> ResumoAsync(
        FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        return ResumoDoFormularioDaConvocacao.De(pedido.Convocacao.Convocacao.Id, pedido.Pedido, situacoes, timeProvider.GetUtcNow());
    }

    private Result<FormularioDaConvocacaoDto> Montar(
        FormularioDeUmaConvocacao pedido, PreenchimentoDoCandidato guardado,
        AvaliacaoDaConvocacao avaliacao, FormularioDaConvocacaoResumoDto resumo)
    {
        Result<FormularioApresentadoDoProcessoDto?> apresentado = ProjecaoDoFormularioDaVersao.Projetar(
            pedido.Convocacao.Versao.Congelada, pedido.Pedido.Formulario.Codigo, registroCodecs, acervoDaComprovacao: null);
        Result<DocumentosDaInscricaoDto> documentos = DocumentosDaConvocacao.Projetar(pedido, avaliacao, acervo);
        if (apresentado.IsFailure || documentos.IsFailure)
        {
            return Result<FormularioDaConvocacaoDto>.Failure((apresentado.IsFailure ? apresentado.Error : documentos.Error)!);
        }

        return Result<FormularioDaConvocacaoDto>.Success(new FormularioDaConvocacaoDto(
            apresentado.Value!, resumo, guardado.Respostas, Pessoas(guardado), Aceites(guardado),
            DadosConhecidos(pedido, avaliacao), documentos.Value!, pedido.Revisao.ETag));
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
