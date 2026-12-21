namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RecopiaDosNomesDasBancasTests
{
    [Fact]
    public void RecopiarAoCongelar_NomesVivos_AtualizaFaseEBancasPreservandoDemaisAtributos()
    {
        ProcessoSeletivo processo = Processo();
        FaseCronograma fase = processo.CronogramaFases.Single();
        BancaRequerida bancaDaFase = fase.BancasRequeridas.Last();
        BancaDaEtapa bancaDaEtapa = processo.Etapas.Single().Bancas.Single();
        TipoDeBancaCopiado anteriorDaFase = bancaDaFase.Tipo;
        TipoDeBancaCopiado anteriorDaEtapa = bancaDaEtapa.Tipo;
        Result resultado = processo.RecopiarAoCongelar(Copias(new Dictionary<Guid, string> { [fase.TipoFaseOrigemId] = "Fase atual" }, new Dictionary<Guid, string> { [anteriorDaFase.OrigemId] = "Banca atual", [anteriorDaEtapa.OrigemId] = "Banca atual" }));
        resultado.IsSuccess.Should().BeTrue();
        fase.TipoFaseNome.Should().Be("Fase atual");
        ConferirTipo(bancaDaFase.Tipo, anteriorDaFase);
        ConferirTipo(bancaDaEtapa.Tipo, anteriorDaEtapa);
    }

    [Fact]
    public void RecopiarAoCongelar_SemNomesVivos_PreservaNomesGravados()
    {
        ProcessoSeletivo processo = Processo();
        FaseCronograma fase = processo.CronogramaFases.Single();
        string nomeDaFase = fase.TipoFaseNome;
        TipoDeBancaCopiado bancaDaFase = fase.BancasRequeridas.Last().Tipo;
        TipoDeBancaCopiado bancaDaEtapa = processo.Etapas.Single().Bancas.Single().Tipo;
        Result resultado = processo.RecopiarAoCongelar(Copias(new Dictionary<Guid, string>(), new Dictionary<Guid, string>()));
        resultado.IsSuccess.Should().BeTrue();
        fase.TipoFaseNome.Should().Be(nomeDaFase);
        fase.BancasRequeridas.Last().Tipo.Should().Be(bancaDaFase);
        processo.Etapas.Single().Bancas.Single().Tipo.Should().Be(bancaDaEtapa);
    }

    [Fact]
    public void RecopiarONomeDoTipo_NomeNoLimite_RecopiaNome()
    {
        FaseCronograma fase = Processo().CronogramaFases.Single();
        string nome = new('N', FaseCronograma.TipoFaseNomeMaxLength);

        fase.RecopiarONomeDoTipo(new Dictionary<Guid, string> { [fase.TipoFaseOrigemId] = nome }, new Dictionary<Guid, string>());

        fase.TipoFaseNome.Should().Be(nome);
    }

    [Fact]
    public void RecopiarONomeDoTipo_NomeAcimaDoLimite_MantemNomeGravado()
    {
        FaseCronograma fase = Processo().CronogramaFases.Single();
        string nomeGravado = fase.TipoFaseNome;
        string nome = new('N', FaseCronograma.TipoFaseNomeMaxLength + 1);

        fase.RecopiarONomeDoTipo(new Dictionary<Guid, string> { [fase.TipoFaseOrigemId] = nome }, new Dictionary<Guid, string>());

        fase.TipoFaseNome.Should().Be(nomeGravado);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RecopiarONomeDoTipo_NomeVazioOuEmBranco_MantemNomeGravado(string nome)
    {
        FaseCronograma fase = Processo().CronogramaFases.Single();
        string nomeGravado = fase.TipoFaseNome;

        fase.RecopiarONomeDoTipo(new Dictionary<Guid, string> { [fase.TipoFaseOrigemId] = nome }, new Dictionary<Guid, string>());

        fase.TipoFaseNome.Should().Be(nomeGravado);
    }

    private static ProcessoSeletivo Processo()
    {
        EtapaProcesso etapa = ApoioDasBancasDoProcesso.NovaEtapa("Prova", 1);
        etapa.DefinirBancas([ApoioDasBancasDoProcesso.DeRecursosDaEtapa(3, 2)]);
        return ApoioDasBancasDoProcesso.ProcessoComEtapas([ApoioDasBancasDoProcesso.DeRecursosDaFase(3, 2)], etapa);
    }

    private static void ConferirTipo(TipoDeBancaCopiado atual, TipoDeBancaCopiado anterior)
    {
        atual.Nome.Should().Be("Banca atual");
        atual.OrigemId.Should().Be(anterior.OrigemId);
        atual.Codigo.Should().Be(anterior.Codigo);
        atual.Papel.Should().Be(anterior.Papel);
        atual.ExigeDuasOuMaisBancas.Should().Be(anterior.ExigeDuasOuMaisBancas);
        atual.EncerraRecursoNaPrimeiraInstancia.Should().Be(anterior.EncerraRecursoNaPrimeiraInstancia);
        atual.TiposDeDecisaoJulgados.Should().Equal(anterior.TiposDeDecisaoJulgados);
    }

    private static CopiasDoCongelamento Copias(Dictionary<Guid, string> fases, Dictionary<Guid, string> bancas) => new(
        new Dictionary<string, CopiaDoItemNoCatalogo>(), new HashSet<string>(), new Dictionary<Guid, UnidadeResponsavelSnapshot>(),
        new ProtecaoVigenteDasExigencias(new Dictionary<string, ClassificacaoDeProtecao>(), new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>()),
        MunicipiosConferidosNoGeo.Nenhum, new Dictionary<Guid, PadraoDeArquivoDoTipo>())
    { NomesDosTiposVivos = new(fases, bancas) };
}
