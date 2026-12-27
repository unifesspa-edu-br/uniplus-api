namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca.ConfiguracaoComConsultaAoInepDeTeste;

/// <summary>
/// O ato de julgar recurso é o da banca que a configuração aponta para julgar o recurso de algum item, a dedicada ao recurso ou,
/// sem ela, a que avaliou, e o da banca que ainda tem recurso pendente.
/// </summary>
public sealed class AtoDoRecursoDaBancaTests
{
    private static ConfiguracaoVigente Vigente(FaseCronograma fase, params EtapaProcesso[] etapas) => new(
        Guid.CreateVersion7(), 1, Configuracao([fase], etapas),
        DadosEdital.Criar("001/2026", DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(30), Guid.CreateVersion7()).Value!,
        new Dictionary<string, TipoDeAtoCongelado>(), new Dictionary<string, DadoDerivadoCongelado>(), null!);

    private static FaseCronograma FaseQueHomologaComRecurso() => HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(1);

    private static BancaRequerida Do(FaseCronograma fase, TipoDeBanca tipo) => fase.BancasRequeridas.Single(banca => banca.Tipo.Codigo == tipo);

    private static IReadOnlyList<AtoAutorizadoDaBanca> Atos(ConfiguracaoVigente vigente, params Guid[] comRecursoPendente) =>
        AtoAutorizadoDaBanca.ContextosDoRecurso(vigente, comRecursoPendente.ToHashSet());

    [Fact(DisplayName = "A banca dedicada ao recurso na fase dá o ato, com a versão, a unidade da fase e sem etapa")]
    public void BancaDedicadaDaFase_DaOAto()
    {
        FaseCronograma fase = FaseQueHomologaComRecurso();
        BancaRequerida recurso = Do(fase, TipoDeBanca.AnaliseDeRecursos);
        ConfiguracaoVigente vigente = Vigente(fase);

        AtoAutorizadoDaBanca ato = Atos(vigente).Should().ContainSingle().Subject;

        ato.VersaoConfiguracaoId.Should().Be(vigente.VersaoConfiguracaoId);
        ato.Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
        ato.Vinculos.BancaId.Should().Be(recurso.Id);
        ato.Vinculos.EtapaId.Should().BeNull();
    }

    [Fact(DisplayName = "Com a banca dedicada na configuração vigente, a avaliadora que ainda tem recurso pendente também tem ato, com a fase e a unidade vigentes")]
    public void AvaliadoraComRecursoPendente_TambemTemAto()
    {
        FaseCronograma fase = FaseQueHomologaComRecurso();
        (Guid dedicada, Guid avaliadora) = (Do(fase, TipoDeBanca.AnaliseDeRecursos).Id, Do(fase, TipoDeBanca.HomologacaoDasInscricoes).Id);
        ConfiguracaoVigente vigente = Vigente(fase);

        IReadOnlyList<AtoAutorizadoDaBanca> atos = Atos(vigente, avaliadora);

        atos.Select(static ato => ato.Vinculos.BancaId).Should().Equal(dedicada, avaliadora);
        atos.Should().OnlyContain(ato => ato.VersaoConfiguracaoId == vigente.VersaoConfiguracaoId
            && ato.Fase == new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
    }

    [Fact(DisplayName = "Com a banca dedicada ao recurso e sem recurso pendente, as outras bancas da fase não têm ato")]
    public void SemRecursoPendente_SoADedicadaTemAto()
    {
        FaseCronograma fase = FaseQueHomologaComRecurso();

        Atos(Vigente(fase)).Select(static ato => ato.Vinculos.BancaId).Should().Equal(Do(fase, TipoDeBanca.AnaliseDeRecursos).Id);
    }

    [Fact(DisplayName = "A banca dedicada que tem recurso pendente aparece uma vez só")]
    public void DedicadaComRecursoPendente_UmAtoSo()
    {
        FaseCronograma fase = FaseQueHomologaComRecurso();
        Guid dedicada = Do(fase, TipoDeBanca.AnaliseDeRecursos).Id;

        Atos(Vigente(fase), dedicada).Should().ContainSingle().Which.Vinculos.BancaId.Should().Be(dedicada);
    }

    [Fact(DisplayName = "Sem banca dedicada ao recurso, a banca que avaliou a decisão recorrida dá o ato")]
    public void SemDedicada_AAvaliadoraDaOAto()
    {
        BancaRequerida homologacao = BancaDeHomologacao("homologacao");
        FaseCronograma fase = FaseComRecurso([homologacao], UnidadesDeTeste.Ceps);

        Atos(Vigente(fase)).Should().ContainSingle()
            .Which.Vinculos.BancaId.Should().Be(homologacao.Id);
    }

    [Fact(DisplayName = "A banca dedicada ao recurso na etapa leva a etapa nos vínculos")]
    public void BancaDedicadaDaEtapa_LevaAEtapa()
    {
        BancaDaEtapa recursoDaEtapa = BancaDaEtapa.Criar(Chave("recurso_da_etapa"), TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra());
        FaseCronograma fase = FaseQueHomologaComRecurso();
        EtapaProcesso etapa = EtapaDaNota(fase.Codigo, BancaDeHomologacaoNaEtapa("homologacao_da_etapa"), recursoDaEtapa);

        Atos(Vigente(fase, etapa)).Single(ato => ato.Vinculos.BancaId == recursoDaEtapa.Id).Vinculos.EtapaId.Should().Be(etapa.Id);
    }

    [Fact(DisplayName = "A banca de recurso da etapa que declara unidade é decidida nessa unidade, e a da fase segue a unidade da fase")]
    public void EtapaComUnidadeDasBancas_AUnidadeDaEtapaDecide()
    {
        BancaDaEtapa recursoDaEtapa = BancaDaEtapa.Criar(Chave("recurso_da_etapa"), TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra());
        FaseCronograma fase = FaseQueHomologaComRecurso();
        EtapaProcesso etapa = EtapaDaNota(fase.Codigo, BancaDeHomologacaoNaEtapa("homologacao_da_etapa"), recursoDaEtapa);
        etapa.DefinirUnidadeDasBancas(UnidadesDeTeste.Cga);

        IReadOnlyList<AtoAutorizadoDaBanca> atos = Atos(Vigente(fase, etapa), Do(fase, TipoDeBanca.AnaliseDeRecursos).Id);

        atos.Single(ato => ato.Vinculos.BancaId == recursoDaEtapa.Id).Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Cga.OrigemId));
        atos.Single(ato => ato.Vinculos.EtapaId is null).Fase.Should().Be(new UnidadeDaFase(fase.Id, UnidadesDeTeste.Ceps.OrigemId));
    }

    [Fact(DisplayName = "A fase sem unidade responsável não tem ato de julgar recurso")]
    public void FaseSemUnidade_NaoTemAto()
    {
        FaseCronograma fase = FaseComRecurso([BancasDeTeste.DeRecursosDaFase()], unidade: null);

        Atos(Vigente(fase)).Should().BeEmpty();
    }
}
