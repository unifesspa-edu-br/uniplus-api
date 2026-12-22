namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere mudanças na banca responsável por itens já publicados. O item se acha pelo ato e pelo papel que o documento enviado
/// escreve, porque a posição dele na lista enviada não é a posição na versão base.
/// </summary>
public static class ConferenciaDoProdutoJaPublicadoNaRetificacao
{
    public static IReadOnlyList<FieldError> Conferir(AlteracoesDoDocumento alteracoes, DeclaracoesDoDocumento enviado, AndamentoDasFases andamento)
    {
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(enviado);
        ArgumentNullException.ThrowIfNull(andamento);
        return [.. alteracoes.Itens.Select(MudancaDaBancaResponsavelDoProduto.De).OfType<MudancaDaBancaResponsavelDoProduto>()
            .Select(mudanca => Recusa(mudanca, enviado, andamento)).OfType<FieldError>()];
    }

    private static FieldError? Recusa(MudancaDaBancaResponsavelDoProduto mudanca, DeclaracoesDoDocumento enviado, AndamentoDasFases andamento)
    {
        IdentidadeDoItemDoEdital? item = mudanca.Lugar == LugarDaBanca.Etapa ? ItemDaEtapa(mudanca, enviado, andamento) : ItemDaFase(mudanca, enviado, andamento);
        return item is null || !andamento.Dados.ItensPublicados.Contains(item) ? null
            : new FieldError(mudanca.Ponteiro, new DomainError(RetificacaoErrorCodes.AlteracaoAindaNaoAceita,
                $"A banca responsável pelo item do ato {item.AtoCodigo} não pode ser alterada porque o item já foi publicado."));
    }

    private static IdentidadeDoItemDoEdital? ItemDaFase(MudancaDaBancaResponsavelDoProduto mudanca, DeclaracoesDoDocumento enviado, AndamentoDasFases andamento)
    {
        FaseCronograma? fase = andamento.FasesDaBase.FirstOrDefault(fase => fase.Chave.Valor == mudanca.ChaveDoLugar);
        ProdutoDaFase? produto = ProdutoDaBase(mudanca,
            enviado.Fases.FirstOrDefault(fase => fase.Chave == mudanca.ChaveDoLugar)?.Publicacoes.Produtos, fase?.Produtos);
        return fase is null || produto is null ? null : IdentidadeDoItemDoEdital.DaFase(fase, produto);
    }

    private static IdentidadeDoItemDoEdital? ItemDaEtapa(MudancaDaBancaResponsavelDoProduto mudanca, DeclaracoesDoDocumento enviado, AndamentoDasFases andamento)
    {
        EtapaProcesso? etapa = andamento.EtapasDaBase.FirstOrDefault(etapa => etapa.Chave.Valor == mudanca.ChaveDoLugar);
        ProdutoDaEtapa? produto = ProdutoDaBase(mudanca,
            enviado.Etapas.FirstOrDefault(etapa => etapa.Chave == mudanca.ChaveDoLugar)?.PublicacoesPrevistas, etapa?.Produtos);
        return etapa is null || produto is null ? null : IdentidadeDoItemDoEdital.DaEtapa(etapa, produto);
    }

    private static T? ProdutoDaBase<T>(MudancaDaBancaResponsavelDoProduto mudanca, IReadOnlyList<ProdutoNoDocumento>? enviados, IReadOnlyCollection<T>? daBase)
        where T : class, IProdutoPublicado
    {
        ProdutoNoDocumento? enviado = enviados?.FirstOrDefault(produto => produto.PosicaoNoDocumento == mudanca.PosicaoDoProduto);
        return enviado is null ? null : daBase?.FirstOrDefault(produto => produto.AtoCodigo == enviado.AtoCodigo && produto.Papel == enviado.Papel);
    }
}
