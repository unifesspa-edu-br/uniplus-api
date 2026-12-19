namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.CenarioDeProcesso;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes.CondicoesDeHomologacaoParaTestes;

public sealed class PrecedenciaDaImportacaoDoInepTests
{
    private static BancaRequerida Banca() => BancaRequerida.Criar(ChaveLocal.Criar("a").Value,
        TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.ImportacaoDasNotasDoInep), [], BancasDeTeste.Regra());
    private static EtapasDoProcesso Etapa() => Etapas(EtapaNaFase("NOTA") with { NotaDoEnem = true });
    private static ModeloDeFase Homologacao() => new ModeloDeFase("HOMOLOGACAO", 2).Homologando(
        RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", [Alternativa(ConfirmacaoDoInep(2026, "MOTIVO"))]));
    private static OpcaoDoDado Edicao(string ano) => OpcaoDoDado.Criar("EDICOES_DO_ENEM", ano, ano, 0).Value!;
    private static Veredicto Conferir(ModeloDeFase importacao, ModeloDeFase homologacao, string ano = "2026") =>
        PrecedenciaDaImportacaoDoInep.Conferir(Fases(importacao, homologacao), Etapa(), [Edicao(ano)]);
    private static ModeloDeFase Importacao() => new("NOTA", 1) { Bancas = [Banca()] };

    [Theory]
    [InlineData(1, 2, true)]
    [InlineData(2, 2, false)]
    [InlineData(3, 2, false)]
    [InlineData(4, 2, false)]
    public void Conferir_Periodos_ComparaFimComInicio(int fim, int inicio, bool esperado) =>
        Conferir(Importacao().Janela(0, fim), Homologacao().Janela(inicio, 5)).Conforme.Should().Be(esperado);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conferir_ExtremoAusente_Recusa(bool faltaFim)
    {
        ModeloDeFase importacao = Importacao().Janela(0, 1);
        ModeloDeFase homologacao = Homologacao().Janela(2, 5);
        Veredicto resultado = Conferir(faltaFim ? importacao with { Fim = null } : importacao,
            faltaFim ? homologacao : homologacao with { Inicio = null });
        resultado.Causas.Should().ContainSingle();
    }

    [Fact]
    public void Conferir_EdicaoNaoDeclarada_NaoGeraCausa() =>
        Conferir(Importacao().Janela(0, 3), Homologacao().Janela(2, 5), "2025").Causas.Should().BeEmpty();

    [Fact]
    public void Conferir_DuasFasesComMesmaEdicao_Aceita() =>
        PrecedenciaDaImportacaoDoInep.Conferir(Fases(Importacao().Janela(0, 1), Homologacao().Janela(2, 5),
            Homologacao() with { Codigo = "OUTRA", Ordem = 3, Inicio = ModeloDeFase.Abertura.AddDays(3) }), Etapa(), [Edicao("2026")])
            .Conforme.Should().BeTrue();

    [Fact]
    public void Conferir_SemCondicao_Aceita() =>
        PrecedenciaDaImportacaoDoInep.Conferir(Fases(new ModeloDeFase("NOTA", 1)), Etapa(), []).Conforme.Should().BeTrue();

    [Fact]
    public void Conferir_RegraRecusada_FicaSemJulgar()
    {
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do([Homologacao().Adotada()], ComPartesRecusadas("fases[0].regraDeHomologacao"));
        PrecedenciaDaImportacaoDoInep.Conferir(cronograma, Etapa(), []).Indeterminado.Should().BeTrue();
    }
}
