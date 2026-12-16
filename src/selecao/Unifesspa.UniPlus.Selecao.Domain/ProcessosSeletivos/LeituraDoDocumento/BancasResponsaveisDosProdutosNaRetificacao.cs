namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record BancaResponsavelLidaDoProduto(LugarDaBanca Lugar, string ChaveDoLugar, string AtoCodigo, PapelDaPublicacaoPrevista? Papel, string? BancaResponsavelChave);

internal sealed record BancasResponsaveisDosProdutosLidas(IReadOnlyList<BancaResponsavelLidaDoProduto> Itens);

internal static class BancasResponsaveisDosProdutosNaRetificacao
{
    internal static BancasResponsaveisDosProdutosLidas Ler(DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao, AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(declaracoes);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(alteracoes);
        return new([.. alteracoes.Itens.Select(MudancaDaBancaResponsavelDoProduto.De)
            .Where(static mudanca => mudanca is not null)
            .Select(mudanca => LerMudanca(mudanca!, declaracoes, configuracao))
            .Where(static lida => lida is not null).Select(static lida => lida!)]);
    }

    private static BancaResponsavelLidaDoProduto? LerMudanca(MudancaDaBancaResponsavelDoProduto mudanca, DeclaracoesDoDocumento declaracoes, ConfiguracaoDeclarada configuracao)
    {
        if (mudanca.Lugar == LugarDaBanca.Etapa)
        {
            EtapaNoDocumento? etapa = declaracoes.Etapas.FirstOrDefault(item => item.Chave == mudanca.ChaveDoLugar);
            EtapaProcesso? existente = configuracao.Avaliacao.Etapas.FirstOrDefault(item => item.Chave.Valor == mudanca.ChaveDoLugar);
            return LerProduto(mudanca, etapa?.PublicacoesPrevistas, existente?.Produtos);
        }

        FaseNoDocumento? fase = declaracoes.Fases.FirstOrDefault(item => item.Chave == mudanca.ChaveDoLugar);
        FaseCronograma? faseExistente = configuracao.Cronograma.CronogramaFases.FirstOrDefault(item => item.Chave.Valor == mudanca.ChaveDoLugar);
        return LerProduto(mudanca, fase?.Publicacoes.Produtos, faseExistente?.Produtos);
    }

    private static BancaResponsavelLidaDoProduto? LerProduto<T>(MudancaDaBancaResponsavelDoProduto mudanca, IReadOnlyList<ProdutoNoDocumento>? produtos, IReadOnlyCollection<T>? existentes)
        where T : IProdutoPublicado
    {
        ProdutoNoDocumento? produto = produtos?.FirstOrDefault(item => item.PosicaoNoDocumento == mudanca.PosicaoDoProduto);
        if (produto is null || existentes is null || !existentes.Any(item => item.AtoCodigo == produto.AtoCodigo && item.Papel == produto.Papel))
            return null;

        return new(mudanca.Lugar, mudanca.ChaveDoLugar, produto.AtoCodigo, produto.Papel, produto.BancaResponsavelChave);
    }
}
