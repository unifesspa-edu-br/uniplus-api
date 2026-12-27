namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Queries.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A lista dos recursos que a banca tem a reexaminar. Nada é decifrado; as inscrições exibidas ficam no registro de acessos.</summary>
public sealed class ListagemDosReexames(
    IReexamesDosRecursos reexames, AcessoAsInscricoesExibidas exibidas, INumerosDasInscricoes numeros,
    IIdentificacaoDasInscricoes identificacao, TimeProvider relogio)
{
    internal async Task<ListaDeReexamesDaBanca> ListarAsync(
        ListarReexamesDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        PaginaDeReexames pagina = await reexames
            .ListarAsync(query.ProcessoSeletivoId, leitor.BancaId, relogio.GetUtcNow(), query.Pagina, cancellationToken)
            .ConfigureAwait(false);
        Guid[] inscricoes = [.. pagina.Itens.Select(static item => item.InscricaoId).Distinct()];
        await exibidas.RegistrarAsync(leitor.Decisao, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> daInscricao = await numeros
            .LerAsync(query.ProcessoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> nomes = await identificacao
            .LerNomesAsync(query.ProcessoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);

        return new([.. pagina.Itens.Select(item => Item(item, daInscricao[item.InscricaoId], nomes.GetValueOrDefault(item.InscricaoId)))],
            pagina.Anterior, pagina.Proximo, pagina.Total);
    }

    private static ReexameNaListaDto Item(ReexameNaLista reexame, string numero, string? nome)
    {
        IReadOnlyList<DocumentoDoReexame> documentos = DocumentoDoReexame.Agrupar(reexame.Arquivos, reexame.Conclusoes);

        return new(reexame.RecursoId, numero, nome,
            new(reexame.ChamadaId, reexame.NumeroDaChamada.Valor),
            CodigoComRotulo<SituacaoDoReexame>.De(DocumentoDoReexame.SituacaoDoConjunto(documentos)),
            reexame.FimDoPrazo, documentos.Count, DocumentoDoReexame.ConcluidoEm(documentos, reexame.Conclusoes));
    }
}
