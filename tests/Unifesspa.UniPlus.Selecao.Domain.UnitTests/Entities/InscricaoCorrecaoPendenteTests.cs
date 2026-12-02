namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class InscricaoCorrecaoPendenteTests
{
    [Fact]
    public void SalvarNaCorrecao_CanceladaComPrecondicaoEFormularioInvalidos_RecusaCancelamentoPrimeiro()
    {
        Inscricao inscricao = NovaInscricaoEnviada();
        inscricao.Cancelar(null, "conta-1", Instante(), PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        CorrecaoPendente correcao = CriarCorrecao(inscricao);
        Result resultado = inscricao.SalvarNaCorrecao(correcao, Invalido(), Admitidas, PrecondicaoIfMatch.Ausente);
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.InscricaoCancelada);
    }

    [Fact]
    public void SalvarNaCorrecao_PrecondicaoObsoletaEFormularioInvalido_RecusaSemAlterarEstado()
    {
        Inscricao inscricao = NovaInscricaoEnviada();
        CorrecaoPendente correcao = CriarCorrecao(inscricao);
        FormularioDaInscricao anterior = correcao.Formulario;
        int revisao = inscricao.Revisao;
        Result resultado = inscricao.SalvarNaCorrecao(correcao, Invalido(), Admitidas, PrecondicaoIfMatch.DeTags(["\"obsoleta\""]));
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.PrecondicaoFalhou);
        correcao.Formulario.Should().BeSameAs(anterior);
        inscricao.Revisao.Should().Be(revisao);
    }

    [Fact]
    public void SalvarNaCorrecao_RecusasIndependentes_AcumulaComoNoRascunho()
    {
        Inscricao rascunho = NovaInscricao();
        Inscricao inscricao = NovaInscricaoEnviada();
        CorrecaoPendente correcao = CriarCorrecao(inscricao);
        FormularioDaInscricao anterior = correcao.Formulario;
        int revisao = inscricao.Revisao;
        Result esperado = rascunho.Salvar(Invalido(), Admitidas, PrecondicaoIfMatch.DeTags([rascunho.ETag]));
        Result resultado = inscricao.SalvarNaCorrecao(correcao, Invalido(), Admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag]));
        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            esperado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)));
        resultado.Errors.Should().HaveCount(3);
        correcao.Formulario.Should().BeSameAs(anterior);
        inscricao.Revisao.Should().Be(revisao);
    }

    [Fact]
    public void SalvarNaCorrecao_GravacoesValidas_PreservamAusenteEFormularioEnviadoEAvancamUmaVezCada()
    {
        Inscricao inscricao = NovaInscricaoEnviada();
        CorrecaoPendente correcao = CriarCorrecao(inscricao);
        FormularioDaInscricao enviado = inscricao.Formulario;
        int revisao = inscricao.Revisao;
        Salvar(inscricao, correcao, Respostas(("RG_NUMERO", "123456"))).IsSuccess.Should().BeTrue();
        inscricao.Revisao.Should().Be(revisao + 1);
        Salvar(inscricao, correcao, new Dictionary<string, JsonElement>()).IsSuccess.Should().BeTrue();
        inscricao.Revisao.Should().Be(revisao + 2);
        correcao.Formulario.Preenchimento.Respostas["RG_NUMERO"].GetString().Should().Be("123456");
        inscricao.Formulario.Should().BeSameAs(enviado);
        inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("RG_NUMERO");
    }

    [Fact]
    public void ComACorrecao_FormularioAlterado_DevolveVisaoSemAlterarOriginal()
    {
        Inscricao inscricao = NovaInscricaoEnviada();
        CorrecaoPendente correcao = CriarCorrecao(inscricao);
        Salvar(inscricao, correcao, Respostas(("RG_NUMERO", "123456"))).IsSuccess.Should().BeTrue();
        FormularioDaInscricao enviado = inscricao.Formulario;
        Inscricao visao = inscricao.ComACorrecao(correcao);
        visao.Should().NotBeSameAs(inscricao);
        visao.Formulario.Should().BeSameAs(correcao.Formulario);
        visao.Id.Should().Be(inscricao.Id);
        visao.Revisao.Should().Be(inscricao.Revisao);
        inscricao.Formulario.Should().BeSameAs(enviado);
        inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("RG_NUMERO");
    }

    private static CorrecaoPendente CriarCorrecao(Inscricao inscricao) => CorrecaoPendente.Criar(inscricao.Id, Guid.NewGuid(), inscricao.Formulario);

    private static Result Salvar(Inscricao inscricao, CorrecaoPendente correcao, Dictionary<string, JsonElement> respostas) =>
        inscricao.SalvarNaCorrecao(correcao, Recebido(respostas, SemGrupos(), SemAceites()), Admitidas, PrecondicaoIfMatch.DeTags([inscricao.ETag]));

    private static PreenchimentoDoCandidato Invalido() => PreenchimentoDoCandidato.ParaValidacao(
        OpcoesDeCursoDaInscricao.Reidratar(Guid.Empty, null),
        new Dictionary<string, JsonElement> { ["INEXISTENTE"] = JsonSerializer.SerializeToElement("valor"), ["DESEJA_NOME_SOCIAL"] = JsonSerializer.SerializeToElement("inválido") },
        SemGrupos(), SemAceites());
}
