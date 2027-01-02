namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Acrescenta à conferência do resultado o ato e o prazo de recurso da publicação já feita ou, enquanto não há publicação, se a conta pode
/// publicar agora.
/// </summary>
public sealed class PublicacaoNaConferenciaDaChamada(
    IVerificadorDeAcesso verificador, IDocumentoAPublicarRepository arquivos, ICertameDivulgadoRepository certames, IPrazoDeRecursoRepository prazos)
{
    internal async Task<ConferenciaDoResultadoPreliminarDto> AcrescentarAsync(ChamadaLocalizada chamada, CiclosDosItensDoEdital ciclos,
        ConferenciaDoResultadoPreliminarDto resposta, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtoDoProcesso> originais = ciclos.Cadeias.PublicacoesOriginaisDe(chamada.Item.Ocorrencia(chamada.Chamada.ChamadaId));

        return originais.Count == 0
            ? resposta with { PodePublicar = await PodePublicarAsync(chamada, resposta, cancellationToken).ConfigureAwait(false) }
            : await ComOAtoAsync(originais[^1], ciclos, resposta, cancellationToken).ConfigureAwait(false);
    }

    // A capacidade não se registra: a publicação decide de novo e registra a negativa.
    private async Task<bool> PodePublicarAsync(
        ChamadaLocalizada chamada, ConferenciaDoResultadoPreliminarDto resposta, CancellationToken cancellationToken) =>
        resposta.Impedimentos.Count == 0 && await verificador.PodeAsync(PermissaoSelecao.DocumentosDaFasePublicar.Requisito,
            AcessoAoProcesso.ResourceDaFase(chamada.Origem.Fase, chamada.Origem.ProcessoId), cancellationToken)
            .ConfigureAwait(false) == ResultadoDoAcesso.Permitido;

    // O ato é o que vale hoje, com as correções; o prazo é o que a publicação original abriu, que a correção não altera.
    private async Task<ConferenciaDoResultadoPreliminarDto> ComOAtoAsync(AtoDoProcesso original, CiclosDosItensDoEdital ciclos,
        ConferenciaDoResultadoPreliminarDto resposta, CancellationToken cancellationToken)
    {
        AtoDoProcessoDto ato = await ProjecaoDosAtosDoProcesso.ProjetarUmAsync(original.ProcessoSeletivoId,
            ciclos.Cadeias.Correcoes.CadeiaDaPublicacao(original)[^1], arquivos, certames, cancellationToken).ConfigureAwait(false);
        PrazoDeRecurso? prazo = (await prazos.ListarDoProcessoAsync(original.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(aberto => aberto.AtoId == original.Id);

        return resposta with { Ato = ato, Recurso = prazo is null ? null : PrazoDeRecursoAbertoDto.De(prazo) };
    }
}
