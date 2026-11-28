namespace Unifesspa.UniPlus.Selecao.ArchTests;

using ArchUnitNET.Fluent;
using ArchUnitNET.Fluent.Syntax.Elements.Members.MethodMembers;
using ArchUnitNET.Fluent.Syntax.Elements.Members.PropertyMembers;
using ArchUnitNET.xUnit;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.ArchTests.Modelos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

using Type = System.Type;

/// <summary>
/// Os valores da inscrição se criam por fábrica e não se alteram: o construtor não é público, nenhuma propriedade
/// aceita atribuição, e as transições do estado só existem depois da conferência.
/// </summary>
public sealed class ValoresDaInscricaoImutaveisTests
{
    private const string TransicoesDoEstado = @"^(SubmeterAposConferencia|CancelarAposConferencia)\(";

    private static MethodMembersShouldConjunction SemConstrutorPublico(Type tipo) =>
        MethodMembers().That().AreDeclaredIn(tipo).And().AreConstructors().Should().NotBePublic();

    private static PropertyMembersShouldConjunction SemPropriedadeAtribuivel(Type tipo) =>
        PropertyMembers().That().AreDeclaredIn(tipo).And().ArePublic().And().AreNotStatic()
            .Should().NotHavePublicSetter().AndShould().NotHaveInitOnlySetter();

    private static MethodMembersShouldConjunction SemMetodoPublicoCom(Type tipo, string nomeCasando) =>
        MethodMembers().That().AreDeclaredIn(tipo).And().ArePublic().Should().NotHaveNameMatching(nomeCasando);

    private static void Reprova(IArchRule regra)
    {
        Action verificar = () => regra.Check(ArquiteturaDaSelecao.Produto);

        verificar.Should().Throw<FailedArchRuleException>();
    }

    private static void Aprova(IArchRule regra) => regra.Check(ArquiteturaDaSelecao.Produto);

    [Theory(DisplayName = "O valor da inscrição não tem construtor público nem propriedade que aceite atribuição")]
    [InlineData(typeof(CancelamentoDaInscricao))]
    [InlineData(typeof(TitularDaInscricao))]
    [InlineData(typeof(OpcoesDeCursoDaInscricao))]
    [InlineData(typeof(EstadoDaInscricao))]
    public void ValorDaInscricao_CriaSePorFabricaESemAtribuicao(Type valor)
    {
        Aprova(SemConstrutorPublico(valor));
        Aprova(SemPropriedadeAtribuivel(valor));
    }

    [Fact(DisplayName = "As transições do estado da inscrição não são públicas: só a conferência as alcança")]
    public void EstadoDaInscricao_TransicoesNaoSaoPublicas() =>
        Aprova(SemMetodoPublicoCom(typeof(EstadoDaInscricao), TransicoesDoEstado));

    [Fact(DisplayName = "Controle: a regra do construtor reprova o tipo que só tem construtor público e não reprova o que só tem propriedade atribuível")]
    public void Controle_RegraDoConstrutorReprovaSoOConstrutorPublico()
    {
        Reprova(SemConstrutorPublico(typeof(ValorComSoConstrutorPublico)));
        Aprova(SemConstrutorPublico(typeof(ValorComSoPropriedadeAtribuivel)));
        Aprova(SemConstrutorPublico(typeof(ValorComSoPropriedadeDeInicializacao)));
    }

    [Fact(DisplayName = "Controle: a regra da propriedade reprova a que aceita atribuição ou inicialização e não reprova o tipo que só tem construtor público")]
    public void Controle_RegraDaPropriedadeReprovaSoAPropriedadeAtribuivel()
    {
        Reprova(SemPropriedadeAtribuivel(typeof(ValorComSoPropriedadeAtribuivel)));
        Reprova(SemPropriedadeAtribuivel(typeof(ValorComSoPropriedadeDeInicializacao)));
        Aprova(SemPropriedadeAtribuivel(typeof(ValorComSoConstrutorPublico)));
    }

    [Fact(DisplayName = "Controle: a regra reprova um contrato de leitura, que tem construtor público e propriedades atribuíveis")]
    public void Controle_RegraReprovaContratoDeLeitura()
    {
        Reprova(SemConstrutorPublico(typeof(SnapshotVigenteDto)));
        Reprova(SemPropriedadeAtribuivel(typeof(SnapshotVigenteDto)));
    }

    [Fact(DisplayName = "Controle: a regra das transições reprova um tipo que expõe método público com o nome procurado")]
    public void Controle_RegraReprovaTipoComMetodoPublicoDeMesmoNome() =>
        Reprova(SemMetodoPublicoCom(typeof(ProcessoSeletivo), @"^Retificar\("));
}
