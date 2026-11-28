namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Autorizacao.Domain.UnitTests.ApoioDoPedido;

/// <summary>
/// O campo obrigatório ausente chega ao domínio e é recusado como obrigatório, junto das demais recusas; o informado segue
/// recusado pelo motivo próprio.
/// </summary>
public sealed class CamposObrigatoriosAusentesTests
{
    private const string Emissor = "https://idp.test/realms/unifesspa";
    private const string ContaIdPaulo = "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0001";
    private const string ContaIdDiogo = "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0002";
    private const string ContaIdIsabella = "0e6b9a40-1c11-4f8e-9d52-6a1f0b2c0003";

    private static readonly Identidade Paulo = new(Emissor, ContaIdPaulo);

    [Fact(DisplayName = "Documento da versão sem tamanho é recusado como obrigatório no campo")]
    public void DocumentoDaVersao_TamanhoAusente_RecusaObrigatorio() =>
        Resumo(DocumentoDaVersao.ValidarTamanho(null)).Should().Equal(("tamanhoDoDocumento", CodigosDeValidacao.Obrigatorio));

    [Theory(DisplayName = "Documento da versão com tamanho zero ou acima do limite segue recusado pela faixa")]
    [InlineData(0L)]
    [InlineData(PdfDeclarado.TamanhoMaximoBytes + 1)]
    public void DocumentoDaVersao_TamanhoForaDaFaixa_RecusaPelaFaixa(long tamanho) =>
        Resumo(DocumentoDaVersao.ValidarTamanho(tamanho)).Should().Equal(("tamanhoDoDocumento", PerfilErrorCodes.DocumentoInvalido));

    [Fact(DisplayName = "Anexo do pedido sem tamanho é recusado como obrigatório, sem criar o anexo")]
    public void AnexoDoPedido_TamanhoAusente_RecusaObrigatorio()
    {
        PedidoDeConcessao pedido = PedidoDeConcessaoBuilder.Pedido().AguardandoGestor();

        Result<AnexoDoPedido> resultado = pedido.NovoAnexo(null);

        Resumo(resultado.Errors).Should().Equal(("tamanhoDoPdf", CodigosDeValidacao.Obrigatorio));
        pedido.Anexos.Should().BeEmpty();
    }

    [Theory(DisplayName = "Anexo do pedido com tamanho zero ou acima do limite segue recusado pela faixa")]
    [InlineData(0L)]
    [InlineData(PdfDeclarado.TamanhoMaximoBytes + 1)]
    public void AnexoDoPedido_TamanhoForaDaFaixa_RecusaPelaFaixa(long tamanho) =>
        Resumo(PedidoDeConcessaoBuilder.Pedido().AguardandoGestor().NovoAnexo(tamanho).Errors)
            .Should().Equal(("tamanhoDoPdf", PedidoErrorCodes.AnexoInvalido));

    [Fact(DisplayName = "Instalação sem o tamanho do PDF e com número inválido devolve as duas recusas juntas")]
    public void Instalacao_TamanhoAusenteENumeroInvalido_Acumula()
    {
        Result<Instalacao> resultado = Instalacao.Iniciar(Paulo, DoisGestores(), Emissor, "  ", null, Agora);

        Resumo(resultado.Errors).Should().Equal(
            ("numeroDoDocumento", InstalacaoErrorCodes.DocumentoInvalido),
            ("tamanhoDoPdf", CodigosDeValidacao.Obrigatorio));
    }

    [Theory(DisplayName = "Instalação com tamanho do PDF zero ou acima do limite segue recusada pela faixa")]
    [InlineData(0L)]
    [InlineData(PdfDeclarado.TamanhoMaximoBytes + 1)]
    public void Instalacao_TamanhoForaDaFaixa_RecusaPelaFaixa(long tamanho) =>
        Resumo(Instalacao.Iniciar(Paulo, DoisGestores(), Emissor, "123", tamanho, Agora).Errors)
            .Should().Equal(("tamanhoDoPdf", InstalacaoErrorCodes.DocumentoInvalido));

    [Fact(DisplayName = "Instalação sem a lista de gestores é recusada como obrigatória, junto da recusa do documento")]
    public void Instalacao_GestoresAusentes_RecusaObrigatorioEAcumula()
    {
        Result<Instalacao> resultado = Instalacao.Iniciar(Paulo, null, Emissor, "123", null, Agora);

        Resumo(resultado.Errors).Should().Equal(
            ("gestores", CodigosDeValidacao.Obrigatorio),
            ("tamanhoDoPdf", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Instalação com a lista de gestores e o documento completos continua aceita")]
    public void Instalacao_Completa_Aceita() =>
        Instalacao.Iniciar(Paulo, DoisGestores(), Emissor, "123", 1024, Agora).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "Instalação com a lista vazia continua recusada como gestores inválidos")]
    public void Instalacao_GestoresVazios_RecusaGestoresInvalidos() =>
        Resumo(Instalacao.Iniciar(Paulo, [], Emissor, "123", 1024, Agora).Errors)
            .Should().Equal(("gestores", InstalacaoErrorCodes.GestoresInvalidos));

    [Fact(DisplayName = "Pedido sem perfil é recusado como obrigatório, junto da justificativa inválida")]
    public void PedidoDeConcessao_PerfilAusente_AcumulaComAJustificativa()
    {
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.RecusarSemPerfil(
            new PartesDoPedido(Betina, null), new DeclaracaoDoPedido("curta"), Dominios, Agora);

        Resumo(resultado.Errors).Should().Equal(
            ("perfilId", CodigosDeValidacao.Obrigatorio),
            ("justificativa", PedidoErrorCodes.JustificativaInvalida));
    }

    [Fact(DisplayName = "Pedido sem perfil com data de validade já vencida acumula a recusa da validade, entre a justificativa e o beneficiário")]
    public void PedidoDeConcessao_PerfilAusenteEValidadeVencida_Acumula()
    {
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.RecusarSemPerfil(
            new PartesDoPedido(Marlene, "leandro@gmail.com"), new DeclaracaoDoPedido("curta") with { ValidaAteSugerida = Agora.AddDays(-1) }, Dominios, Agora);

        Resumo(resultado.Errors).Should().Equal(
            ("perfilId", CodigosDeValidacao.Obrigatorio),
            ("justificativa", PedidoErrorCodes.JustificativaInvalida),
            ("validaAteSugerida", PedidoErrorCodes.ValidadeInvalida),
            ("beneficiarioEmail", PedidoErrorCodes.BeneficiarioInvalido));
    }

    [Fact(DisplayName = "Pedido sem perfil, para outra pessoa e com e-mail não institucional, acumula a recusa do beneficiário")]
    public void PedidoDeConcessao_PerfilAusenteEBeneficiarioInvalido_Acumula()
    {
        ResultadoDaCriacaoDoPedido resultado = CriacaoDoPedido.RecusarSemPerfil(
            new PartesDoPedido(Marlene, "leandro@gmail.com"), new DeclaracaoDoPedido(new string('a', 40)), Dominios, Agora);

        Resumo(resultado.Errors).Should().Equal(
            ("perfilId", CodigosDeValidacao.Obrigatorio),
            ("beneficiarioEmail", PedidoErrorCodes.BeneficiarioInvalido));
    }

    [Fact(DisplayName = "Providência sem concessão é recusada como obrigatória, junto do tipo e do fundamento inválidos")]
    public void Providencia_ConcessaoAusente_AcumulaComTipoEFundamento()
    {
        Result<Providencia> resultado = Providencia.RecusarSemConcessao(new SolicitacaoDaProvidencia(null, "curto"));

        resultado.Errors.Select(static e => e.Field).Should().Equal("concessaoId", "tipo", "fundamento");
        resultado.Errors[0].Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "Envio de decisões com decisão sem concessão recusa a posição como obrigatória, junto da decisão inválida")]
    public void EnvioDaGestao_ConcessaoAusente_AcumulaComDecisaoInvalida()
    {
        var cenario = new CenarioDeMigracao(protegido: false);
        Concessao outra = cenario.Conceder(CenarioDeMigracao.Leandro);
        RevisaoDasConcessoesDoPerfil revisao = cenario.Abrir();
        PedidoDoEnvio pedido = new([new(outra.Id, null)], false, [new(1, ResultadoDaMigracao.Migrar)]);

        Result resultado = revisao.EnviarDecisoesDaGestao(pedido, CenarioDeMigracao.Autoria(PerfisDeTeste.Autor), cenario.Contexto(CenarioDeMigracao.Abertura.AddHours(1)));

        Resumo(resultado.Errors).Should().Equal(
            ("decisoes[1].concessaoId", CodigosDeValidacao.Obrigatorio),
            (null, RevisaoDasConcessoesErrorCodes.DecisoesInvalidas));
        revisao.Decisoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Etapa da proteção de dados com várias decisões sem concessão recusa cada posição")]
    public void EtapaDaProtecao_VariasConcessoesAusentes_RecusaCadaPosicao()
    {
        var cenario = new CenarioDeMigracao(protegido: true);
        RevisaoDasConcessoesDoPerfil revisao = cenario.Abrir();
        PedidoDaEtapaDaProtecao pedido = new([], false, [new(0, ResultadoDaMigracao.Migrar), new(2, ResultadoDaMigracao.Recusar)]);

        Result resultado = revisao.DecidirEtapaDaProtecao(pedido, CenarioDeMigracao.Autoria(PerfisDeTeste.Autor), cenario.Contexto(CenarioDeMigracao.Abertura.AddHours(1)));

        Resumo(resultado.Errors).Should().Equal(
            ("decisoes[0].concessaoId", CodigosDeValidacao.Obrigatorio),
            ("decisoes[2].concessaoId", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Envio de decisões com o item sem concessão e com decisão inválida no mesmo item devolve as duas recusas")]
    public void EnvioDaGestao_ConcessaoAusenteEDecisaoInvalidaNoMesmoItem_RecusaAsDuas()
    {
        var cenario = new CenarioDeMigracao(protegido: false);
        RevisaoDasConcessoesDoPerfil revisao = cenario.Abrir();
        PedidoDoEnvio pedido = new([], false, [new(0, null)]);

        Result resultado = revisao.EnviarDecisoesDaGestao(pedido, CenarioDeMigracao.Autoria(PerfisDeTeste.Autor), cenario.Contexto(CenarioDeMigracao.Abertura.AddHours(1)));

        Resumo(resultado.Errors).Should().Equal(
            ("decisoes[0].concessaoId", CodigosDeValidacao.Obrigatorio),
            (null, RevisaoDasConcessoesErrorCodes.DecisoesInvalidas));
        revisao.Decisoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Etapa da proteção de dados com o item sem concessão e com decisão inválida no mesmo item devolve as duas recusas")]
    public void EtapaDaProtecao_ConcessaoAusenteEDecisaoInvalidaNoMesmoItem_RecusaAsDuas()
    {
        var cenario = new CenarioDeMigracao(protegido: true);
        RevisaoDasConcessoesDoPerfil revisao = cenario.Abrir();
        PedidoDaEtapaDaProtecao pedido = new([], false, [new(0, null)]);

        Result resultado = revisao.DecidirEtapaDaProtecao(pedido, CenarioDeMigracao.Autoria(PerfisDeTeste.Autor), cenario.Contexto(CenarioDeMigracao.Abertura.AddHours(1)));

        Resumo(resultado.Errors).Should().Equal(
            ("decisoes[0].concessaoId", CodigosDeValidacao.Obrigatorio),
            (null, RevisaoDasConcessoesErrorCodes.DecisoesInvalidas));
    }

    private static IdentidadeInformada[] DoisGestores() =>
        [.. new[] { ContaIdDiogo, ContaIdIsabella }.Select(contaId => new IdentidadeInformada(Emissor, contaId, $"{contaId}@uniplus-test.local"))];

    private static (string? Campo, string Codigo)[] Resumo(IEnumerable<FieldError> recusas) =>
        [.. recusas.Select(static e => (e.Field, e.Error.Code))];
}
