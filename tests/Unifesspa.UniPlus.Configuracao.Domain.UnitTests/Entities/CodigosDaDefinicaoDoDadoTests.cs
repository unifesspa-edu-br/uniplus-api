namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.DadoCandidatoDeTeste;

public sealed class CodigosDaDefinicaoDoDadoTests
{
    [Theory]
    [InlineData(TipoDoDado.Opcao)]
    [InlineData(TipoDoDado.SimOuNao)]
    public void Criar_FonteDesconhecida_Recusa(TipoDoDado dominio) =>
        Criar(definicao: Definicao with { Dominio = dominio, FonteValores = CodigoInformado<FonteValoresDado>.Ler("INEXISTENTE") })
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.FonteValoresInvalida);

    [Theory]
    [InlineData(TipoDoDado.Texto)]
    [InlineData(TipoDoDado.SimOuNao)]
    public void Criar_FormatoDesconhecido_Recusa(TipoDoDado dominio) =>
        Criar(definicao: Definicao with { Dominio = dominio, FonteValores = null, Formato = CodigoInformado<FormatoTexto>.Ler("INEXISTENTE") })
            .Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.FormatoInvalido);

    [Fact]
    public void Criar_DominioFonteEFormatoDesconhecidos_AcumulaNaOrdem()
    {
        Result<DadoCandidato> resultado = Criar(definicao: DefinicaoInvalida());
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("dominio", DadoCandidatoErrorCodes.DominioInvalido), ("cardinalidade", DadoCandidatoErrorCodes.CardinalidadeInvalida),
            ("fonteValores", DadoCandidatoErrorCodes.FonteValoresInvalida), ("formato", DadoCandidatoErrorCodes.FormatoInvalido),
            ("pontoResolucao", DadoCandidatoErrorCodes.PontoResolucaoObrigatorio),
            ("escopo", DadoCandidatoErrorCodes.EscopoInvalido), ("finalidadeTratamento", DadoCandidatoErrorCodes.FinalidadeTratamentoObrigatoria));
    }

    private static DefinicaoDoDado DefinicaoInvalida() => Definicao with
    {
        Dominio = CodigoInformado<TipoDoDado>.Ler("INEXISTENTE"),
        Cardinalidade = CodigoInformado<QuantidadeDeValores>.Ler("INEXISTENTE"),
        FonteValores = CodigoInformado<FonteValoresDado>.Ler("INEXISTENTE"),
        Formato = CodigoInformado<FormatoTexto>.Ler("INEXISTENTE"),
        PontoResolucao = "",
        Escopo = CodigoInformado<EscopoDado>.Ler("INEXISTENTE"),
        FinalidadeTratamento = "",
    };

    [Fact]
    public void Criar_DominioInvalidoComValoresConhecidos_NaoConfereCoerencia()
    {
        DefinicaoDoDado definicao = Definicao with { Dominio = CodigoInformado<TipoDoDado>.Ler("INEXISTENTE"), Formato = FormatoTexto.Cpf };
        Criar(definicao: definicao).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.DominioInvalido);
    }
}
