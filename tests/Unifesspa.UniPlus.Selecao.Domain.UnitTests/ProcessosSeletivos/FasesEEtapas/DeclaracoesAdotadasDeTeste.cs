namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A fase e a etapa que um documento lido entrega, adotadas sem conferência, e a configuração declarada que as reúne com a
/// origem que a leitura montou.
/// </summary>
internal static class DeclaracoesAdotadasDeTeste
{
    internal static FaseCronograma Adotada(this ModeloDeFase modelo) =>
        FaseCronograma.Adotar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!, modelo.Origem(), modelo.Decisoes(), modelo.Publicacoes(), modelo.Bancas);

    internal static EtapaProcesso Adotada(this ModeloDeEtapa modelo)
    {
        EtapaProcesso etapa = EtapaProcesso.Adotar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("etapa").Value!,
        modelo.Identificacao(),
        modelo.Avaliacao(),
        modelo.ItensComChave(),
        new JanelaDeTempo(modelo.Inicio, modelo.Fim),
        new PublicacoesDaEtapa(modelo.Produtos, modelo.Recursos, modelo.TiposDeDecisao),
        modelo.Bancas);
        if (modelo.DeclararPublico)
        {
            etapa.DefinirCondicaoDoPublico(ExibicaoDeTeste.Quando("MODALIDADE", Operador.Igual, "AC"));
        }

        return etapa;
    }

    /// <summary>Os itens do modelo como a leitura do documento os entrega: cada um com a chave que o documento declarou.</summary>
    internal static IReadOnlyList<ItemDeAvaliacao> ItensComChave(this ModeloDeEtapa modelo) =>
        [.. modelo.Itens.Select(static (item, posicao) => ItemDeAvaliacao.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar($"item_{posicao + 1}").Value!, item))];

    internal static FieldError Causa(string ponteiro) => new(ponteiro, new DomainError("Leitura.ParteRecusada", "A parte foi recusada na leitura."));

    internal static ParteRecusada Recusada(string colecao, int posicaoDeOrigem) =>
        new(colecao, null, posicaoDeOrigem, Causa($"/{colecao.Replace("[", "/", StringComparison.Ordinal).Replace("]", string.Empty, StringComparison.Ordinal).Replace('.', '/')}/{posicaoDeOrigem}"));

    internal static OrigemNoDocumento ComPartesRecusadas(params string[] colecoes) =>
        new(new Dictionary<string, IReadOnlyList<int>>(), [.. colecoes.Select(static (colecao, posicao) => Recusada(colecao, posicao))]);

    internal static ConfiguracaoDeclarada Lida(
        IReadOnlyList<FaseCronograma> fases, IReadOnlyList<EtapaProcesso> etapas, OrigemNoDocumento origem, ConfiguracaoDeclarada? daRaiz = null)
    {
        ConfiguracaoDeclarada raiz = daRaiz ?? ProcessoConformeFactory.Criar().Declaracao();

        return new ConfiguracaoDeclarada(
            raiz.Identidade,
            CronogramaLido(raiz.Cronograma, fases),
            AvaliacaoLida(raiz.Avaliacao, etapas),
            raiz.Vagas,
            raiz.Exigencias,
            raiz.Coleta,
            raiz.DivulgacaoETaxa)
        {
            Origem = origem,
        };
    }
    private static CronogramaDeclarado CronogramaLido(CronogramaDeclarado anterior, IReadOnlyList<FaseCronograma> fases) =>
        new(anterior.Localidade, anterior.AlgoritmoContagemPrazo, fases)
        {
            ConferenciasDasBancas = new(fases.SelectMany(static parte => parte.BancasRequeridas).Select(static banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], []))),
        };

    private static AvaliacaoDeclarada AvaliacaoLida(AvaliacaoDeclarada anterior, IReadOnlyList<EtapaProcesso> etapas) =>
        new(etapas, anterior.CriteriosDesempate, anterior.Classificacao)
        {
            ConferenciasDasBancas = new(etapas.SelectMany(static parte => parte.Bancas).Select(static banca => new ConferenciaDaBancaDeclarada(
            banca.Chave, [ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7())], []))),
        };

}
