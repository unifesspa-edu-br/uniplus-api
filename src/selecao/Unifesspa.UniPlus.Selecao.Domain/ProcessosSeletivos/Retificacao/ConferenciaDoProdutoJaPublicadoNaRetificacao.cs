namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere mudanças na banca responsável por itens já publicados.</summary>
public static class ConferenciaDoProdutoJaPublicadoNaRetificacao
{
    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. alteracoes.Itens.Select(MudancaDaBancaResponsavelDoProduto.De).OfType<MudancaDaBancaResponsavelDoProduto>()
            .Select(mudanca => Recusa(mudanca, andamento)).OfType<FieldError>()];
    }

    private static FieldError? Recusa(MudancaDaBancaResponsavelDoProduto mudanca, AndamentoDasFases andamento)
    {
        IdentidadeDoItemDoEdital? item = mudanca.Lugar == LugarDaBanca.Etapa ? ItemDaEtapa(mudanca, andamento) : ItemDaFase(mudanca, andamento);
        return item is null || !andamento.Dados.ItensPublicados.Contains(item) ? null
            : new FieldError(mudanca.Ponteiro, new DomainError(RetificacaoErrorCodes.AlteracaoAindaNaoAceita,
                $"A banca responsável pelo item do ato {item.AtoCodigo} não pode ser alterada porque o item já foi publicado."));
    }

    private static IdentidadeDoItemDoEdital? ItemDaFase(MudancaDaBancaResponsavelDoProduto mudanca, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == mudanca.ChaveDoLugar);
        ProdutoDaFase? produto = fase is null ? null : OrdemDaConfiguracao.ProdutosDaFase(fase.Produtos).ElementAtOrDefault(mudanca.PosicaoDoProduto);
        return fase is null || produto is null ? null : IdentidadeDoItemDoEdital.DaFase(fase, produto);
    }

    private static IdentidadeDoItemDoEdital? ItemDaEtapa(MudancaDaBancaResponsavelDoProduto mudanca, AndamentoDasFases andamento)
    {
        EtapaProcesso? etapa = andamento.EtapasDaBase.FirstOrDefault(etapa => etapa.Chave.Valor == mudanca.ChaveDoLugar);
        ProdutoDaEtapa? produto = etapa is null ? null : OrdemDaConfiguracao.ProdutosDaEtapa(etapa.Produtos).ElementAtOrDefault(mudanca.PosicaoDoProduto);
        return etapa is null || produto is null ? null : IdentidadeDoItemDoEdital.DaEtapa(etapa, produto);
    }
}
