namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EnderecoNoEnvioTests
{
    private const string Campo = "ENDERECO_RESIDENCIAL";
    private static readonly RespostasAdmitidas Admitidas = new(
        new Dictionary<string, DefinicaoDaResposta> { [Campo] = new(TipoDoValorDeResposta.Endereco, false, false) },
        new HashSet<string> { Campo }, new Dictionary<string, IReadOnlySet<string>>(), new HashSet<Guid>(),
        new Dictionary<TermoNoFormulario, TermoAdmitido>(), FormulariosDasRespostas.Vazio);

    private static PreenchimentoDoCandidato ComEndereco(string? logradouro, string? bairro, string? cep = "99999-000") =>
        PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement(new { cep, logradouro, bairro, complemento = "Complemento fictício" }) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);

    [Theory]
    [InlineData(null, "Bairro Modelo", InscricaoErrorCodes.EnderecoLogradouroObrigatorio)]
    [InlineData("", "Bairro Modelo", InscricaoErrorCodes.EnderecoLogradouroObrigatorio)]
    [InlineData("  ", "Bairro Modelo", InscricaoErrorCodes.EnderecoLogradouroObrigatorio)]
    [InlineData("Rua Exemplo", null, InscricaoErrorCodes.EnderecoBairroObrigatorio)]
    [InlineData("Rua Exemplo", "", InscricaoErrorCodes.EnderecoBairroObrigatorio)]
    [InlineData("Rua Exemplo", "  ", InscricaoErrorCodes.EnderecoBairroObrigatorio)]
    public void RecusasDoEndereco_NoEnvioComComponenteAusente_RecusaOCampo(string? logradouro, string? bairro, string codigo)
    {
        FieldError recusa = ComEndereco(logradouro, bairro).RecusasDoEndereco(Admitidas, envio: true).Should().ContainSingle().Subject;
        recusa.Field.Should().Be(Campo + (codigo == InscricaoErrorCodes.EnderecoLogradouroObrigatorio ? ".logradouro" : ".bairro"));
        recusa.Error.Code.Should().Be(codigo);
        recusa.Error.Message.Should().NotContain("Complemento fictício").And.NotContain("99999-000");
        if (logradouro is { Length: > 2 }) recusa.Error.Message.Should().NotContain(logradouro);
        if (bairro is { Length: > 2 }) recusa.Error.Message.Should().NotContain(bairro);
    }

    [Fact]
    public void RecusasDoEndereco_NoEnvioComDoisComponentesAusentes_AcumulaRecusas()
    {
        ComEndereco(null, null).RecusasDoEndereco(Admitidas, envio: true).Select(static r => r.Error.Code).Should().Equal(
            InscricaoErrorCodes.EnderecoLogradouroObrigatorio, InscricaoErrorCodes.EnderecoBairroObrigatorio);
    }

    [Fact]
    public void RecusasDoEndereco_SemNumeroComComponentesPreenchidos_Aceita()
    {
        ComEndereco("Rua Exemplo", "Bairro Modelo").RecusasDoEndereco(Admitidas, envio: true).Should().BeEmpty();
    }

    [Fact]
    public void RecusasDoEndereco_NoRascunhoIncompleto_Aceita()
    {
        ComEndereco(null, null).RecusasDoEndereco(Admitidas).Should().BeEmpty();
    }

    [Fact]
    public void RecusasDoEndereco_TotalmenteEmBranco_NaoRecusaComponentes()
    {
        PreenchimentoDoCandidato vazio = PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null),
            new Dictionary<string, JsonElement> { [Campo] = JsonSerializer.SerializeToElement(new { }) },
            new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []);
        vazio.RecusasDoEndereco(Admitidas, envio: true).Should().BeEmpty();
    }
    [Fact]
    public void RecusasDoEndereco_EnderecoOculto_NaoImpedemOEnvio()
    {
        AvaliacaoFormulario avaliacao = FormularioDeTeste.AvaliacaoSemOcultos.Formulario with
        {
            Itens = [new AvaliacaoItem(Campo, "PAGINA", Ternario.Falso, Ternario.Falso, [])],
        };
        IEnumerable<FieldError> recusas = ComEndereco(null, null).RecusasDoEndereco(Admitidas, envio: true);
        PreenchimentoDoCandidato.SemRecusasDeValoresOcultos(recusas, avaliacao).Should().BeEmpty();
    }

}
