namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.BancasDaChamadaDeTeste;

public sealed class LugarQueRecebeConvocadosTests
{
    [Theory(DisplayName = "Só a banca que avalia o mérito e a que confere e pede reenvio recebem convocados")]
    [InlineData(PapelDaBanca.AvaliaOMerito, true)]
    [InlineData(PapelDaBanca.ConfereEPedeReenvio, true)]
    [InlineData(PapelDaBanca.JulgaAPrimeiraInstancia, false)]
    [InlineData(PapelDaBanca.JulgaASegundaInstancia, false)]
    [InlineData(PapelDaBanca.ImportaAsNotasDoInep, false)]
    [InlineData(PapelDaBanca.ImportaCandidatos, false)]
    public void PapelDaBanca_DizSeRecebeConvocados(PapelDaBanca papel, bool recebe) =>
        Lugares(Fase(), [Etapa(1, null, Banca("banca", TipoDeBanca.AnaliseDocumental, papel))]).Should().HaveCount(recebe ? 1 : 0);

    [Fact(DisplayName = "A fase com banca vem antes das etapas dela, que seguem a ordem do edital; a etapa de outra fase não entra")]
    public void Lugares_FaseAntesDasEtapas()
    {
        BancaRequerida daFase = BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, Chave("da_fase"));
        BancaDaEtapa primeira = Banca("primeira", TipoDeBanca.Entrevista);
        BancaDaEtapa segunda = Banca("segunda", TipoDeBanca.Entrevista);

        IReadOnlyList<LugarQueRecebeConvocados> lugares = Lugares(Fase(daFase),
            [Etapa(2, null, segunda), Etapa(1, null, primeira), EtapaDaFase("OUTRA_FASE", 3, null, Banca("alheia", TipoDeBanca.Entrevista))]);

        lugares.Select(static lugar => lugar.Grupos.Single().Single().Id).Should().Equal(daFase.Id, primeira.Id, segunda.Id);
    }

    [Fact(DisplayName = "No mesmo lugar, as bancas se reúnem pelo tipo e pelas categorias que julgam, e a de recurso fica fora")]
    public void Lugar_ReuneAsBancasPeloTipoEPelasCategorias()
    {
        BancaRequerida[] bancas =
        [
            QueJulga("documental_a", "RENDA"),
            QueJulga("documental_b", "RENDA"),
            QueJulga("documental_c", "IDENTIDADE"),
            BancasDeTeste.DaFase(TipoDeBanca.Entrevista, Chave("entrevista")),
            BancasDeTeste.DaFase(TipoDeBanca.AnaliseDeRecursos, Chave("recursos")),
        ];

        Lugares(Fase(bancas), []).Single().Grupos.Select(static grupo => grupo.Select(static banca => banca.Id).ToArray()).Should().BeEquivalentTo(
            new[] { new[] { bancas[0].Id, bancas[1].Id }, [bancas[2].Id], [bancas[3].Id] });
    }

    [Fact(DisplayName = "Sem condição do público, o lugar recebe todos os convocados")]
    public void SemCondicao_RecebeTodos() =>
        Lugares(Fase(), [Etapa(1, null, Banca("banca", TipoDeBanca.Entrevista))]).Single()
            .Recebe(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Verdadeiro);

    private static BancaRequerida QueJulga(string chave, string categoria) =>
        BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental, Chave(chave), exige: false, [CategoriaJulgada.Criar(Guid.CreateVersion7(), categoria, categoria)]);

    private static IReadOnlyList<LugarQueRecebeConvocados> Lugares(FaseCronograma fase, EtapaProcesso[] etapas) =>
        LugarQueRecebeConvocados.Da(fase, Configuracao(fase, etapas, new Dictionary<string, string[]?>()));
}
