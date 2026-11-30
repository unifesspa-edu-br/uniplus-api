namespace Unifesspa.UniPlus.Regras.UnitTests.Formularios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A conferência do vínculo novo no catálogo, quando o pedido diz em que campo cada dado e cada valor foi citado: a recusa
/// aponta o campo, o mesmo dado citado em dois campos é recusado nos dois, e os tipos de recusa saem antes da posição dos campos.
/// </summary>
public sealed class VinculosNovosNosCamposTests
{
    private static readonly VinculosDeDados SemVinculos = VinculosDeDados.De([], []);

    private static VinculosDoCampo Cita(string campo, string dado) => new(campo, VinculosDeDados.De([dado], []));

    private static VinculosDoCampo CitaValor(string campo, string dado, string valor) => new(campo, VinculosDeDados.De([], [], [(dado, valor)]));

    [Fact(DisplayName = "O mesmo dado desativado citado em dois campos gera duas recusas, cada uma no seu campo")]
    public void DoisCamposComOMesmoDadoDesativado_DuasRecusas()
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(Dado("RENDA", "Renda familiar per capita", ativo: false));

        IReadOnlyList<FieldError> recusas = ConferenciaNoCatalogo.VinculosNovosNosCampos(
            catalogo, SemVinculos, [Cita("a[0].dado", "RENDA"), Cita("a[1].dado", "RENDA")]);

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("a[0].dado", VinculoCatalogoErrorCodes.DadoDesativado),
            ("a[1].dado", VinculoCatalogoErrorCodes.DadoDesativado));
    }

    [Fact(DisplayName = "O tipo da recusa vem antes da posição do campo: dado desativado, proteção pendente e valor desativado, nessa ordem")]
    public void TipoDaRecusaAntesDaPosicaoDoCampo()
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(
            Dado("ZONA", "Zona de residência", valores: [new("RURAL", "Zona rural", false)]),
            Dado("BENEFICIO", "Benefício social recebido", protecaoAprovada: false),
            Dado("RENDA", "Renda familiar per capita", ativo: false));

        IReadOnlyList<FieldError> recusas = ConferenciaNoCatalogo.VinculosNovosNosCampos(
            catalogo, SemVinculos, [CitaValor("c[0].valor", "ZONA", "RURAL"), Cita("c[1].dado", "BENEFICIO"), Cita("c[2].dado", "RENDA")]);

        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("c[2].dado", VinculoCatalogoErrorCodes.DadoDesativado),
            ("c[1].dado", VinculoCatalogoErrorCodes.DadoComProtecaoPendente),
            ("c[0].valor", VinculoCatalogoErrorCodes.ValorDesativado));
    }

    [Fact(DisplayName = "O mesmo valor desativado citado em dois campos gera duas recusas, cada uma no seu campo")]
    public void DoisCamposComOMesmoValorDesativado_DuasRecusas()
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(Dado("ZONA", "Zona de residência", valores: [new("RURAL", "Zona rural", false)]));

        IReadOnlyList<FieldError> recusas = ConferenciaNoCatalogo.VinculosNovosNosCampos(
            catalogo, SemVinculos, [CitaValor("c[0].valor", "ZONA", "RURAL"), CitaValor("c[1].valor", "ZONA", "RURAL")]);

        recusas.Select(static recusa => recusa.Field).Should().Equal("c[0].valor", "c[1].valor");
    }

    [Fact(DisplayName = "O campo que cita dado já vinculado não é recusado, e o outro campo sim")]
    public void CampoComDadoJaVinculado_NaoRecusa()
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(
            Dado("RENDA", "Renda familiar per capita", ativo: false), Dado("BENEFICIO", "Benefício social recebido", ativo: false));

        IReadOnlyList<FieldError> recusas = ConferenciaNoCatalogo.VinculosNovosNosCampos(
            catalogo, VinculosDeDados.De(["RENDA"], []), [Cita("c[0].dado", "RENDA"), Cita("c[1].dado", "BENEFICIO")]);

        recusas.Should().ContainSingle().Which.Field.Should().Be("c[1].dado");
    }

    [Fact(DisplayName = "O vínculo novo sem campos continua recusando sem apontar campo, uma recusa por dado")]
    public void VinculoNovo_ContinuaSemCampo()
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(Dado("RENDA", "Renda familiar per capita", ativo: false));

        Result resultado = ConferenciaNoCatalogo.VinculoNovo(catalogo, SemVinculos, VinculosDeDados.De(["RENDA"], []));

        resultado.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
    }

    private static Dictionary<string, DadoDoCatalogo> Catalogo(params DadoDoCatalogo[] dados) =>
        dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);

    private static DadoDoCatalogo Dado(
        string codigo, string nome, bool ativo = true, bool protecaoAprovada = true, IReadOnlyList<ValorDoCatalogo>? valores = null) =>
        new(codigo, nome, TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, OrigemDado.Declarado, "CAMPO_FORMULARIO:" + codigo,
            FonteValoresDado.Catalogo, EscopoDado.Candidato, ativo, valores ?? [], protecaoAprovada);

    [Fact(DisplayName = "Dois valores desativados na mesma condição são duas recusas no mesmo campo, uma para cada valor")]
    public void DoisValoresDesativadosNaMesmaCondicao_UmaRecusaParaCadaValor()
    {
        Dictionary<string, DadoDoCatalogo> catalogo = Catalogo(
            Dado("ZONA", "Zona de residência", valores: [new("RURAL", "Zona rural", false), new("RIBEIRINHA", "Zona ribeirinha", false)]));
        VinculosDoCampo condicao = new("c[0].valor", VinculosDeDados.De([], [], [("ZONA", "RURAL"), ("ZONA", "RIBEIRINHA")]));

        IReadOnlyList<FieldError> recusas = ConferenciaNoCatalogo.VinculosNovosNosCampos(catalogo, SemVinculos, [condicao]);

        recusas.Select(static recusa => recusa.Field).Should().Equal("c[0].valor", "c[0].valor");
        recusas.Select(static recusa => recusa.Error.Message).Should().OnlyHaveUniqueItems();
    }
}
