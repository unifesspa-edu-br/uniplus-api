namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConsumoDasCorrecoesNoEnvioTests
{
    [Fact]
    public void ConsumirNoEnvio_CorrecaoExistente_MarcaAlteradaELimpaRetiradas()
    {
        Guid inscricao = Guid.NewGuid();
        Guid preenchimento = Guid.NewGuid();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(inscricao, preenchimento, Formulario("pendente"));
        correcao.MarcarRetirada(Guid.NewGuid());
        CorrecoesDaInscricao correcoes = new(inscricao, new Dictionary<string, Guid> { ["INSCRICAO"] = preenchimento }, [correcao]);
        correcoes.ConsumirNoEnvio(correcao);
        correcoes.Alteradas.Should().ContainSingle().Which.Should().BeSameAs(correcao);
        correcao.ArquivosRetirados.Should().BeEmpty();
    }

    [Fact]
    public void ConsumirNoEnvio_CorrecaoDeOutroPreenchimento_LancaArgumentException()
    {
        Guid inscricao = Guid.NewGuid();
        CorrecoesDaInscricao correcoes = new(inscricao, new Dictionary<string, Guid> { ["INSCRICAO"] = Guid.NewGuid() }, []);
        CorrecaoPendente outra = CorrecaoPendente.Criar(inscricao, Guid.NewGuid(), Formulario("outro"));
        Action consumir = () => correcoes.ConsumirNoEnvio(outra);
        consumir.Should().Throw<ArgumentException>();
    }

    private static FormularioDaInscricao Formulario(string valor) => FormularioDaInscricao.Reidratar(Guid.NewGuid(),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { ["CAMPO"] = JsonSerializer.SerializeToElement(valor), ["OUTRO"] = JsonSerializer.SerializeToElement("outro formulário") },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(),
        new FormulariosDasRespostas(new Dictionary<string, string> { ["CAMPO"] = "INSCRICAO", ["OUTRO"] = "OUTRO_FORMULARIO" }, [],
            new Dictionary<string, string> { ["INSCRICAO"] = "INSCRICAO", ["OUTRO_FORMULARIO"] = "OUTRO_FORMULARIO" }));
}
