namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CorrecoesEDerivadosTests
{
    private static readonly Guid InscricaoId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid PreenchimentoId = Guid.Parse("10000000-0000-0000-0000-000000000002");

    [Fact]
    public void Distribuir_FormularioSemPreenchimento_LancaExcecao()
    {
        FormularioDaInscricao enviado = Formulario();
        CorrecoesDaInscricao correcoes = new(InscricaoId, new Dictionary<string, Guid>(), []);
        Action distribuir = () => correcoes.Distribuir(enviado, enviado);
        distribuir.Should().Throw<InvalidOperationException>().WithMessage("*formulário INSCRICAO*");
    }

    [Fact]
    public void Distribuir_PreenchimentoDeOutroFormulario_Ignora()
    {
        FormularioDaInscricao enviado = Formulario();
        Guid habilitacaoId = Guid.NewGuid();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(InscricaoId, habilitacaoId, enviado);
        CorrecoesDaInscricao correcoes = new(InscricaoId, new Dictionary<string, Guid>
        { ["INSCRICAO"] = PreenchimentoId, ["HABILITACAO"] = habilitacaoId }, [correcao]);
        correcoes.Distribuir(enviado, enviado);
        correcoes.Novas.Should().BeEmpty();
        correcoes.Alteradas.Should().BeEmpty();
        correcao.Formulario.Should().BeSameAs(enviado);
    }

    [Theory]
    [InlineData("ENDERECO_RESIDENCIAL", "{\"cep\":\"01001000\",\"cidade\":{\"codigoIbge\":\"3550308\",\"uf\":\"SP\"}}", "UF_RESIDENCIA", "MUNICIPIO_RESIDENCIA")]
    [InlineData("DATA_NASCIMENTO", "\"2001-01-01\"", "FAIXA_ETARIA", "FAIXA_ETARIA")]
    public void Sobre_RespostaDeOrigemAlterada_DescartaDerivados(string codigo, string valor, string primeiro, string segundo)
    {
        FormularioDaInscricao enviado = Formulario();
        FormularioDaInscricao visao = Corrigir(enviado, codigo, JsonDocument.Parse(valor).RootElement.Clone());
        visao.Derivados.Should().NotContainKey(primeiro).And.NotContainKey(segundo);
    }

    [Fact]
    public void Sobre_ApenasNomeDaCidadeAlterado_MantemDerivados()
    {
        FormularioDaInscricao enviado = Formulario();
        JsonElement endereco = JsonDocument.Parse("{\"cep\":\"68500000\",\"cidade\":{\"codigoIbge\":\"1504208\",\"nome\":\"Outro nome\",\"uf\":\"PA\"}}").RootElement.Clone();
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas)
        { ["ENDERECO_RESIDENCIAL"] = endereco, ["OUTRO"] = JsonSerializer.SerializeToElement("alterado") };
        FormularioDaInscricao editado = enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas));
        CorrecoesDaInscricao correcoes = new(InscricaoId, new Dictionary<string, Guid> { ["INSCRICAO"] = PreenchimentoId }, []);
        correcoes.Distribuir(editado, enviado);
        correcoes.Novas.Should().ContainSingle();
        correcoes.Sobre(enviado).Derivados.Keys.Should().BeEquivalentTo(enviado.Derivados.Keys);
    }

    [Fact]
    public void Sobre_SemAlteracaoDaOrigem_MantemDerivados()
    {
        FormularioDaInscricao enviado = Formulario();
        Corrigir(enviado, "OUTRO", JsonSerializer.SerializeToElement("alterado")).Derivados.Keys.Should().BeEquivalentTo(enviado.Derivados.Keys);
    }

    private static FormularioDaInscricao Corrigir(FormularioDaInscricao enviado, string codigo, JsonElement valor)
    {
        Dictionary<string, JsonElement> respostas = new(enviado.Preenchimento.Respostas) { [codigo] = valor };
        FormularioDaInscricao editado = enviado.ComPreenchimento(enviado.Preenchimento.ComRespostas(respostas));
        CorrecoesDaInscricao correcoes = new(InscricaoId, new Dictionary<string, Guid> { ["INSCRICAO"] = PreenchimentoId }, []);
        correcoes.Distribuir(editado, enviado);
        return correcoes.Sobre(enviado);
    }

    private static FormularioDaInscricao Formulario()
    {
        Dictionary<string, JsonElement> respostas = RespostasDeclaradas();
        return FormularioDaInscricao.Reidratar(Guid.Empty, PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []), Derivados(),
            new Dictionary<string, DefinicaoDaResposta> { ["ENDERECO_RESIDENCIAL"] = new(TipoDoValorDeResposta.Endereco, false, false) },
            VinculosDosFormularios(respostas));
    }

    private static FormulariosDasRespostas VinculosDosFormularios(Dictionary<string, JsonElement> respostas)
    {
        Dictionary<string, string> dados = respostas.Keys.ToDictionary(static c => c, static _ => "INSCRICAO", StringComparer.Ordinal);
        return new FormulariosDasRespostas(dados, [], new Dictionary<string, string> { ["INSCRICAO"] = "INSCRICAO" });
    }

    private static Dictionary<string, JsonElement> RespostasDeclaradas() => new()
    {
        ["ENDERECO_RESIDENCIAL"] = JsonDocument.Parse("{\"cep\":\"68500000\",\"cidade\":{\"codigoIbge\":\"1504208\",\"nome\":\"Marabá\",\"uf\":\"PA\"}}").RootElement.Clone(),
        ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement("2000-01-01"),
        ["OUTRO"] = JsonSerializer.SerializeToElement("original"),
    };

    private static Dictionary<string, JsonElement> Derivados() => new()
    {
        ["UF_RESIDENCIA"] = JsonSerializer.SerializeToElement("PA"),
        ["MUNICIPIO_RESIDENCIA"] = JsonSerializer.SerializeToElement("1504208"),
        ["FAIXA_ETARIA"] = JsonSerializer.SerializeToElement("ADULTO")
    };
}
