namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;
using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.PedidoDeConcessaoBuilder;

/// <summary>A recusa pela situação do pedido soma-se à do tamanho do anexo, e a criação informa o e-mail que aceitou.</summary>
public sealed class RecusasJuntasDoAnexoEDaCriacaoTests
{
    [Fact(DisplayName = "Anexo de pedido já decidido, com tamanho fora da faixa, devolve as duas recusas: situação e tamanho")]
    public void NovoAnexo_PedidoDecididoComTamanhoInvalido_SomaAsRecusas()
    {
        PedidoDeConcessao pedido = Pedido().AguardandoGestor();
        pedido.Aprovar(Diogo.Identidade, Sensivel, Contexto, Agora);

        Result<AnexoDoPedido> resultado = pedido.NovoAnexo(0);

        Resumo(resultado.Errors).Should().Equal(
            ((string?)null, PedidoErrorCodes.SituacaoInvalida),
            ("tamanhoDoPdf", PedidoErrorCodes.AnexoInvalido));
        pedido.Anexos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Anexo de pedido já decidido, sem tamanho, devolve a situação e o tamanho obrigatório")]
    public void NovoAnexo_PedidoDecididoSemTamanho_SomaAsRecusas()
    {
        PedidoDeConcessao pedido = Pedido().AguardandoGestor();
        pedido.Aprovar(Diogo.Identidade, Sensivel, Contexto, Agora);

        Resumo(pedido.NovoAnexo(null).Errors).Should().Equal(
            ((string?)null, PedidoErrorCodes.SituacaoInvalida),
            ("tamanhoDoPdf", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "A criação informa o e-mail do beneficiário que aceitou, normalizado")]
    public void Criar_ParaOutraPessoa_InformaOEmailAceito()
    {
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.Criar(
            new PartesDoPedido(Betina, " Leandro-Viana84@uniplus-test.local "), PerfilComum(), EscopoDe(PerfilComum()),
            new DeclaracaoDoPedido(Justificativa), Dominios, Catalogo, Agora);

        resultado.EmailAceito.Should().Be(Leandro.Email);
    }

    [Fact(DisplayName = "A criação com o e-mail do beneficiário recusado não informa e-mail aceito")]
    public void Criar_EmailNaoInstitucional_NaoInformaEmailAceito()
    {
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.Criar(
            new PartesDoPedido(Betina, "leandro@gmail.com"), PerfilComum(), EscopoDe(PerfilComum()),
            new DeclaracaoDoPedido(Justificativa), Dominios, Catalogo, Agora);

        (resultado.EmailAceito, resultado.IsFailure).Should().Be(((string?)null, true));
    }

    [Fact(DisplayName = "A criação para si mesmo informa o e-mail verificado do solicitante como aceito, mesmo com outra recusa")]
    public void Criar_ParaSiMesmoComJustificativaCurta_InformaOEmailDoSolicitante()
    {
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.Criar(
            new PartesDoPedido(Betina, null), PerfilComum(), EscopoDe(PerfilComum()),
            new DeclaracaoDoPedido("curta"), Dominios, Catalogo, Agora);

        resultado.EmailAceito.Should().Be(Betina.Email);
        Codigos(resultado).Should().Equal(PedidoErrorCodes.JustificativaInvalida);
    }

    private static (string? Campo, string Codigo)[] Resumo(IEnumerable<FieldError> recusas) =>
        [.. recusas.Select(e => (e.Field, e.Error.Code))];
}
