namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.ApoioDoModeloDeFormulario;
using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.TestSupport.DeclaracoesDeModeloDeTeste;

public sealed class FormatoDosCodigosDoModeloFormularioTests
{
    [Fact]
    public void ConferirCriacao_CodigosNosLimites_Aceita() =>
        Conferir(new string('A', 60), new string('B', 80)).Should().BeEmpty();

    [Theory]
    [InlineData(" MODELO")]
    [InlineData("MODELO ")]
    [InlineData("zq9k")]
    [InlineData("MODELO_Á")]
    public void ConferirCriacao_CodigoInvalido_RecusaSemRepetirValor(string codigo) =>
        ConferirRecusa(Conferir(codigo, null), ModeloFormularioErrorCodes.CodigoFormatoInvalido, codigo);

    [Theory]
    [InlineData(" TIPO")]
    [InlineData("TIPO ")]
    [InlineData("zq9k")]
    [InlineData("TIPO_Á")]
    public void ConferirCriacao_TipoInvalido_RecusaSemRepetirValor(string codigo) =>
        ConferirRecusa(Conferir("MODELO", codigo), ModeloFormularioErrorCodes.TipoProcessoCodigoFormatoInvalido, codigo);

    [Fact]
    public void ConferirCriacao_CodigoCom61Caracteres_Recusa() =>
        ConferirRecusa(Conferir(new string('A', 61), null), ModeloFormularioErrorCodes.CodigoFormatoInvalido, new string('A', 61));

    [Fact]
    public void ConferirCriacao_TipoCom81Caracteres_Recusa() =>
        ConferirRecusa(Conferir("MODELO", new string('B', 81)), ModeloFormularioErrorCodes.TipoProcessoCodigoFormatoInvalido, new string('B', 81));

    [Fact]
    public void ConferirCriacao_TipoAusente_Aceita() => Conferir("MODELO", null).Should().BeEmpty();

    [Fact]
    public void CriarECorrigir_CodigosValidos_GravaComoRecebidos()
    {
        ConteudoDoModelo conteudo = Conteudo([Item("CERTIFICADO", 0)]);
        Result<ModeloFormulario> criado = ModeloFormulario.Criar("MODELO_1", new DescritivoDoModelo("Modelo", null, "TIPO_1"), DeOutraFaseObrigatoria, conteudo, SemCalculados);
        criado.IsSuccess.Should().BeTrue();
        ModeloFormulario modelo = criado.Value!;
        modelo.Codigo.Should().Be("MODELO_1");
        modelo.TipoProcessoCodigo.Should().Be("TIPO_1");
        modelo.Atualizar(new DescritivoDoModelo("Modelo", null, "TIPO_2"), conteudo, SemCalculados).IsSuccess.Should().BeTrue();
        modelo.TipoProcessoCodigo.Should().Be("TIPO_2");
    }

    private static List<FieldError> Conferir(string codigo, string? tipo) =>
        ModeloFormulario.ConferirCriacao(
            codigo, new DescritivoDoModelo("Modelo", null, tipo), DeOutraFaseObrigatoria, Conteudo([Item("CERTIFICADO", 0)]), SemCalculados, leitura: LeituraDoConteudoDoModelo.Inteira(Conteudo([Item("CERTIFICADO", 0)])), dadosRecusadosPeloCatalogo: new HashSet<string>(StringComparer.Ordinal));

    private static void ConferirRecusa(List<FieldError> erros, string codigo, string valor)
    {
        FieldError erro = erros.Should().ContainSingle().Subject;
        erro.Error.Code.Should().Be(codigo);
        erro.Error.Message.Should().NotContain(valor);
    }
}
