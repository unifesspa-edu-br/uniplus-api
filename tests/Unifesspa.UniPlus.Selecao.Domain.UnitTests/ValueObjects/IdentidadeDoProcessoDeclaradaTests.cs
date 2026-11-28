namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class IdentidadeDoProcessoDeclaradaTests
{
    private static readonly IdentificadorLegivel Identificador = IdentificadoresDeTeste.Novo();

    private static UnidadeAdministradoraSnapshot Unidade() =>
        UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!;

    private static IdentidadeDoProcessoDeclarada Completa() =>
        new("Processo Seletivo de Exemplo 2027", OrigemCandidatos.ImportacaoExterna, Identificador, TiposDeProcessoDeTeste.Sisu, Unidade());

    [Fact(DisplayName = "Conferida devolve a identidade completa com os cinco campos")]
    public void Conferida_Completa_DevolveOsCincoCampos()
    {
        IdentidadeDoProcessoDeclarada declarada = Completa();

        IdentidadeDoProcessoConferida conferida = declarada.Conferida();

        conferida.Nome.Should().Be("Processo Seletivo de Exemplo 2027");
        conferida.OrigemCandidatos.Should().Be(OrigemCandidatos.ImportacaoExterna);
        conferida.IdentificadorLegivel.Should().Be(Identificador);
        conferida.TipoProcesso.Should().BeSameAs(declarada.TipoProcesso);
        conferida.UnidadeAdministradora.Should().BeSameAs(declarada.UnidadeAdministradora);
    }

    [Fact(DisplayName = "Conferida lança quando falta o nome")]
    public void Conferida_SemNome_Lanca() =>
        AoConferir(new(null, OrigemCandidatos.ImportacaoExterna, Identificador, TiposDeProcessoDeTeste.Sisu, Unidade()));

    [Fact(DisplayName = "Conferida lança quando o nome tem só espaços")]
    public void Conferida_NomeSoComEspacos_Lanca() =>
        AoConferir(new("   ", OrigemCandidatos.ImportacaoExterna, Identificador, TiposDeProcessoDeTeste.Sisu, Unidade()));

    [Fact(DisplayName = "Conferida lança quando falta a origem dos candidatos")]
    public void Conferida_SemOrigem_Lanca() =>
        AoConferir(new("Processo Seletivo de Exemplo 2027", null, Identificador, TiposDeProcessoDeTeste.Sisu, Unidade()));

    [Fact(DisplayName = "Conferida lança quando falta o identificador legível")]
    public void Conferida_SemIdentificador_Lanca() =>
        AoConferir(new("Processo Seletivo de Exemplo 2027", OrigemCandidatos.ImportacaoExterna, null, TiposDeProcessoDeTeste.Sisu, Unidade()));

    [Fact(DisplayName = "Conferida lança quando falta o tipo de processo")]
    public void Conferida_SemTipo_Lanca() =>
        AoConferir(new("Processo Seletivo de Exemplo 2027", OrigemCandidatos.ImportacaoExterna, Identificador, null, Unidade()));

    [Fact(DisplayName = "Conferida lança quando falta a unidade administradora")]
    public void Conferida_SemUnidade_Lanca() =>
        AoConferir(new("Processo Seletivo de Exemplo 2027", OrigemCandidatos.ImportacaoExterna, Identificador, TiposDeProcessoDeTeste.Sisu, null));

    [Fact(DisplayName = "ComIdentificadorLegivel troca só o identificador e copia o tipo e a unidade")]
    public void ComIdentificadorLegivel_TrocaSoOIdentificador_ECopiaOsAninhados()
    {
        IdentidadeDoProcessoDeclarada original = Completa();
        IdentificadorLegivel novo = IdentificadoresDeTeste.Novo();

        IdentidadeDoProcessoDeclarada nova = original.ComIdentificadorLegivel(novo);

        nova.Should().NotBeSameAs(original);
        nova.IdentificadorLegivel.Should().Be(novo);
        nova.Nome.Should().Be(original.Nome);
        nova.OrigemCandidatos.Should().Be(original.OrigemCandidatos);
        nova.TipoProcesso.Should().Be(original.TipoProcesso).And.NotBeSameAs(original.TipoProcesso);
        nova.UnidadeAdministradora.Should().Be(original.UnidadeAdministradora).And.NotBeSameAs(original.UnidadeAdministradora);
        original.IdentificadorLegivel.Should().Be(Identificador);
    }

    private static void AoConferir(IdentidadeDoProcessoDeclarada incompleta) =>
        incompleta.Invoking(static identidade => identidade.Conferida())
            .Should().Throw<InvalidOperationException>().WithMessage("*incompleta*");
}
