namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services.DadoDeTesteDaAlteracao;

public sealed class CodigosNaAlteracaoDaDefinicaoTests
{
    [Fact]
    public void AlterarDefinicao_EixosInferidosDesconhecidos_RecusaSomenteEixosNaoEditaveis()
    {
        DadoCandidato dado = Derivado("PERFIL");
        DefinicaoDoDado definicao = Definicao(TipoDoDado.SimOuNao) with
        {
            FonteValores = CodigoInformado<FonteValoresDado>.Ler("INEXISTENTE"),
            Formato = CodigoInformado<FormatoTexto>.Ler("INEXISTENTE"),
        };
        Result resultado = dado.AlterarDefinicao(definicao, Catalogo(dado));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("fonteValores", DadoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoDado),
            ("formato", DadoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoDado));
    }

    [Fact]
    public void AlterarDefinicao_DadoDeSistemaComCodigosDesconhecidos_AcumulaRecusas()
    {
        DadoCandidato dado = Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.DadoCandidatoDeTeste.Criar(sistema: true).Value!;
        DefinicaoDoDado definicao = Definicao(null, escopo: null) with
        {
            FonteValores = CodigoInformado<FonteValoresDado>.Ler("INEXISTENTE"),
            Formato = CodigoInformado<FormatoTexto>.Ler("INEXISTENTE"),
            Escopo = CodigoInformado<EscopoDado>.Ler("INEXISTENTE"),
        };
        dado.AlterarDefinicao(definicao, Catalogo(dado)).Errors.Select(static erro => erro.Error.Code).Should().Equal(
            DadoCandidatoErrorCodes.FonteValoresInvalida, DadoCandidatoErrorCodes.FormatoInvalido, DadoCandidatoErrorCodes.EscopoInvalido);
    }

    [Fact]
    public void AlterarDefinicao_EscopoDesconhecidoEmAgregado_RecusaSomenteEixoNaoEditavel()
    {
        DadoCandidato membro = DeMembro("CATEGORIA_RENDA_MEMBRO_FAMILIA");
        DadoCandidato dado = Agregado("CATEGORIAS_RENDA", membro);
        DefinicaoDoDado definicao = Definicao(null, escopo: null) with { Escopo = CodigoInformado<EscopoDado>.Ler("INEXISTENTE") };
        dado.AlterarDefinicao(definicao, Catalogo(membro, dado)).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(DadoCandidatoErrorCodes.EixoNaoEditavelNoTipoDoDado);
    }
}
