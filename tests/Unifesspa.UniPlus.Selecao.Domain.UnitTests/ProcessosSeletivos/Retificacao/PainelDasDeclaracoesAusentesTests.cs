namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FaseDaRetificacaoDeTeste;

public sealed class PainelDasDeclaracoesAusentesTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ItensDasDeclaracoesAusentes_FaseProtegida_MostraAusencia(bool iniciada)
    {
        FaseCronograma fase = Fase(1, "PROVA", (Instante.AddDays(-3), Instante.AddDays(1)));
        EtapaProcesso etapa = EtapaComPeso(Guid.CreateVersion7(), "Etapa", 1, fase.Codigo);
        AndamentoDasFases andamento = new([fase], [etapa], Dados(iniciada ? Iniciadas(fase) : Iniciadas()));
        DeclaracoesAusentesEmFasesProtegidas ausencias = DeclaracoesAusentesEmFasesProtegidas.DaVersao(
            new CronogramaDeclarado(null, null, [fase]), new AvaliacaoDeclarada([etapa], [], null), andamento);
        CadastrosDaConfiguracao cadastros = CadastrosCom(ausencias);
        ConfiguracaoDeclarada declaracao = ProcessoParaMotivos.Rascunho().Declaracao().ComPartesIncluidas([fase], [etapa]);

        IReadOnlyList<ItemConformidade> itens = ChecklistDeConformidade.ItensDasDeclaracoesAusentes(declaracao, cadastros);

        itens.Count.Should().Be(iniciada ? 1 : 0);
        if (iniciada) itens[0].Should().Match<ItemConformidade>(item => item.Ok && item.Mensagem.Contains("mantida ausente", StringComparison.Ordinal));
    }
    private static CadastrosDaConfiguracao CadastrosCom(DeclaracoesAusentesEmFasesProtegidas ausencias)
    {
        CadastrosDaConfiguracao c = CadastrosDeTeste.Padrao;
        return new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos)
        {
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            CatalogoDosDados = c.CatalogoDosDados,
            DeclaracoesAusentesEmFasesProtegidas = ausencias,
        };
    }
}
