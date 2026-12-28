namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TermoAssinadoDaBancaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Pessoa = new("https://emissor", "conta-1", "Fernanda Drumond");
    private static readonly string Resumo = new('a', 64);

    private readonly Guid _processo = Guid.NewGuid();
    private readonly Guid _portaria = Guid.NewGuid();

    [Fact]
    public void IniciarPendente_DadosValidos_GuardaAsChavesDoObjeto()
    {
        TermoAssinadoDaBanca termo = Pendente();

        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
        termo.ObjectKey.Should().Be($"selecao/termos-da-banca/{_processo:D}/{termo.Id:D}.pdf");
        termo.ChaveDefinitivaPrevista.Should().Be($"selecao/termos-da-banca/{_processo:D}/{termo.Id:D}/confirmado.pdf");
        termo.TipoDeMidia.Should().Be("application/pdf");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(TermoAssinadoDaBanca.TamanhoMaximoBytes + 1)]
    public void IniciarPendente_TamanhoForaDoLimite_Recusa(long tamanho) =>
        TermoAssinadoDaBanca.IniciarPendente(Pedido(tamanho)).Error!.Code.Should().Be(PortariaErrorCodes.TermoInvalido);

    [Fact]
    public void EnviarParaVerificacao_DaPortariaENoPrazo_LigaOTermoAConta()
    {
        TermoAssinadoDaBanca termo = Pendente();

        termo.EnviarParaVerificacao(_portaria, Pessoa, "etiqueta", Agora).IsSuccess.Should().BeTrue();

        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        (termo.Emissor, termo.ContaId, termo.ETag, termo.EnviadoEm).Should().Be((Pessoa.Emissor, Pessoa.ContaId, "etiqueta", Agora));
    }

    [Fact]
    public void EnviarParaVerificacao_DeOutraPortariaVencidoJaEnviadoOuSemEtiqueta_Recusa()
    {
        Pendente().EnviarParaVerificacao(Guid.NewGuid(), Pessoa, "etiqueta", Agora).IsFailure.Should().BeTrue();
        Pendente().EnviarParaVerificacao(_portaria, Pessoa, "etiqueta", Agora.AddHours(1)).IsFailure.Should().BeTrue();
        Pendente().EnviarParaVerificacao(_portaria, Pessoa, " ", Agora).IsFailure.Should().BeTrue();
        EmVerificacao().EnviarParaVerificacao(_portaria, Pessoa, "outra", Agora).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void RegistrarVerificado_EmVerificacao_GuardaACopiaConferida()
    {
        TermoAssinadoDaBanca termo = EmVerificacao();

        termo.RegistrarVerificado(100, Resumo, Agora, termo.ChaveDefinitivaPrevista).Should().BeTrue();

        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        (termo.TamanhoBytes, termo.HashSha256, termo.ObjectKeyConfirmado).Should().Be((100L, Resumo, termo.ChaveDefinitivaPrevista));
        termo.PodeSerSubstituido.Should().BeFalse();
    }

    [Fact]
    public void Resultado_ForaDaVerificacao_NaoMudaOTermo()
    {
        TermoAssinadoDaBanca termo = Pendente();

        termo.RegistrarVerificado(100, Resumo, Agora, termo.ChaveDefinitivaPrevista).Should().BeFalse();
        termo.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha, Agora).Should().BeFalse();
        termo.RegistrarReenvioNecessario().Should().BeFalse();
        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
    }

    [Fact]
    public void RecusaEReenvio_DeixamOTermoSerSubstituido()
    {
        TermoAssinadoDaBanca recusado = EmVerificacao();
        TermoAssinadoDaBanca perdido = EmVerificacao();

        recusado.RegistrarRecusa(MotivoDeRecusaDoArquivo.PdfComSenha, Agora).Should().BeTrue();
        perdido.RegistrarReenvioNecessario().Should().BeTrue();

        recusado.PodeSerSubstituido.Should().BeTrue();
        perdido.PodeSerSubstituido.Should().BeTrue();
    }

    [Fact]
    public void PodeSerAproveitado_SomenteVerificadoDaMesmaContaNoMesmoProcesso()
    {
        TermoAssinadoDaBanca termo = EmVerificacao();
        termo.PodeSerAproveitado(_processo, Pessoa).Should().BeFalse();

        termo.RegistrarVerificado(100, Resumo, Agora, termo.ChaveDefinitivaPrevista);

        termo.PodeSerAproveitado(_processo, Pessoa).Should().BeTrue();
        termo.PodeSerAproveitado(Guid.NewGuid(), Pessoa).Should().BeFalse();
        termo.PodeSerAproveitado(_processo, new PessoaDaBanca(Pessoa.Emissor, "conta-2")).Should().BeFalse();
    }

    private PedidoDeEnvioDoTermo Pedido(long tamanho) => new(_processo, _portaria, tamanho, Agora.AddHours(1), Pessoa);

    private TermoAssinadoDaBanca Pendente() => TermoAssinadoDaBanca.IniciarPendente(Pedido(100)).Value!;

    private TermoAssinadoDaBanca EmVerificacao()
    {
        TermoAssinadoDaBanca termo = Pendente();
        termo.EnviarParaVerificacao(_portaria, Pessoa, "etiqueta", Agora);
        return termo;
    }
}
