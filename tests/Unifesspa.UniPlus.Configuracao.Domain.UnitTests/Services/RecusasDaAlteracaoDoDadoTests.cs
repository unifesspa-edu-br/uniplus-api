namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Services.DadoDeTesteDaAlteracao;

public sealed class RecusasDaAlteracaoDoDadoTests
{
    [Theory]
    [InlineData(true, DadoValorDominioErrorCodes.DescricaoTamanho)]
    [InlineData(false, DadoValorDominioErrorCodes.DescricaoObrigatoria)]
    public void CorrigirValor_ValorAusenteETextoInvalido_Acumula(bool longo, string codigo)
    {
        DadoCandidato dado = Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.DadoCandidatoDeTeste.Criar().Value!;
        string? descricao = longo ? new string('x', DadoValorDominio.DescricaoMaxLength + 1) : null;
        dado.CorrigirValor("AUSENTE", descricao, null).Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", codigo), (null, DadoValorDominioErrorCodes.NaoEncontrado));
    }

    [Fact]
    public void AlterarDefinicao_Sistema_AcumulaVocabularioDefinicaoEProtecao()
    {
        DadoCandidato dado = Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.DadoCandidatoDeTeste.Criar(sistema: true).Value!;
        DefinicaoDoDado definicao = Definicao(null, escopo: null) with
        {
            Dominio = CodigoInformado<TipoDoDado>.Ler("INVALIDO"),
            PontoResolucao = "HABILITACAO",
            ClassificacaoProtecao = CodigoInformado<ClassificacaoDeProtecao>.Ler("INVALIDO"),
        };
        dado.AlterarDefinicao(definicao, Catalogo(dado)).Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("dominio", DadoCandidatoErrorCodes.DominioInvalido), (null, DadoCandidatoErrorCodes.DefinicaoDoDadoDeSistemaTravada),
            ("classificacaoProtecao", DadoCandidatoErrorCodes.ClassificacaoProtecaoInvalida));
    }

    [Fact]
    public void RecusasDaDefinicao_SemDado_ConfereVocabularioEProtecao()
    {
        DefinicaoDoDado definicao = Definicao(null, escopo: null) with
        {
            Dominio = CodigoInformado<TipoDoDado>.Ler("INVALIDO"),
            ClassificacaoProtecao = CodigoInformado<ClassificacaoDeProtecao>.Ler("INVALIDO"),
        };
        DadoCandidato.RecusasDaDefinicaoQueNaoDependemDoDado(definicao).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("dominio", DadoCandidatoErrorCodes.DominioInvalido), ("classificacaoProtecao", DadoCandidatoErrorCodes.ClassificacaoProtecaoInvalida));
    }
}
