namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CorrecaoPendenteTests
{
    [Fact]
    public void Criar_ParteDoFormulario_IniciaComParteSemAlterarOOriginal()
    {
        FormularioDaInscricao enviado = Formulario("Pessoa fictícia");
        CorrecaoPendente correcao = CorrecaoPendente.Criar(Guid.NewGuid(), Guid.NewGuid(), enviado);
        enviado.Preenchimento.Respostas["NOME"].GetString().Should().Be("Pessoa fictícia");
        correcao.Formulario.Should().BeEquivalentTo(enviado);
        CorrecaoPendente.Criar(Guid.NewGuid(), Guid.NewGuid(), enviado).Formulario.Should().BeEquivalentTo(enviado);
    }

    [Fact]
    public void MarcarRetirada_ArquivoMarcadoDuasVezes_MantemUmaMarca()
    {
        CorrecaoPendente correcao = CorrecaoPendente.Criar(Guid.NewGuid(), Guid.NewGuid(), Formulario("Pessoa fictícia"));
        Guid arquivo = Guid.NewGuid();
        correcao.MarcarRetirada(arquivo);
        correcao.MarcarRetirada(arquivo);
        correcao.ArquivosRetirados.Should().Equal(arquivo);
    }

    [Fact]
    public void ConsumirNoEnvio_LimpaRetiradasEMantemOConteudo()
    {
        CorrecaoPendente correcao = CorrecaoPendente.Criar(Guid.NewGuid(), Guid.NewGuid(), Formulario("Pessoa fictícia"));
        correcao.MarcarRetirada(Guid.NewGuid());
        FormularioDaInscricao antes = correcao.Formulario;
        correcao.ConsumirNoEnvio();
        correcao.Formulario.Should().BeSameAs(antes);
        correcao.ArquivosRetirados.Should().BeEmpty();
    }

    private static FormularioDaInscricao Formulario(string nome) => FormularioDaInscricao.Reidratar(Guid.NewGuid(),
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { ["NOME"] = JsonSerializer.SerializeToElement(nome) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
        new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio);
}
