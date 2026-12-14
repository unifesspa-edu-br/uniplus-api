namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class TermoAssinadoDaBancaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static TermoAssinadoDaBanca Criar() => TermoAssinadoDaBanca.Criar(Guid.NewGuid(), 100, Agora.AddHours(1));
    private static FakeTimeProvider Relogio() => new(Agora);

    [Fact]
    public void Criar_ComDadosValidos_IniciaPendente()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Pendente);
        termo.ExpiraEm.Should().Be(Agora.AddHours(1));
    }

    [Fact]
    public void Criar_TamanhoZero_Recusa()
    {
        FluentActions.Invoking(() => TermoAssinadoDaBanca.Criar(Guid.NewGuid(), 0, null)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void MarcarEmVerificacao_Pendente_RegistraEnvioERepublicacao()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.MarcarEmVerificacao("etiqueta", Relogio()).Should().BeTrue();
        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
        termo.EnviadoEm.Should().Be(Agora);
        termo.Publicacoes.Should().Be(1);
        termo.ProximaPublicacaoEm.Should().Be(Agora.AddMinutes(10));
    }

    [Fact]
    public void MarcarEmVerificacao_JaEmVerificacao_Recusa()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.MarcarEmVerificacao("etiqueta", Relogio());
        termo.MarcarEmVerificacao("outra", Relogio()).Should().BeFalse();
    }

    [Fact]
    public void RegistrarPublicacao_EmVerificacao_AtualizaPrazo()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.MarcarEmVerificacao("etiqueta", Relogio());
        termo.RegistrarPublicacao(Relogio());
        termo.Publicacoes.Should().Be(2);
        termo.ProximaPublicacaoEm.Should().Be(Agora.AddMinutes(20));
    }

    [Fact]
    public void Verificar_EmVerificacao_RegistraResumoEInstante()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.MarcarEmVerificacao("etiqueta", Relogio());
        termo.Verificar(100, new string('a', 64), Relogio()).Should().BeTrue();
        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        termo.HashSha256.Should().Be(new string('a', 64));
        termo.VerificadoEm.Should().Be(Agora);
    }

    [Fact]
    public void Verificar_ResumoInvalido_Recusa()
    {
        TermoAssinadoDaBanca termo = Criar();
        FluentActions.Invoking(() => termo.Verificar(1, "invalido", Relogio())).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Verificar_Pendente_NaoAlteraSituacao()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.Verificar(1, new string('a', 64), Relogio()).Should().BeFalse();
    }

    [Fact]
    public void Recusar_EmVerificacao_RegistraMotivoEInstante()
    {
        TermoAssinadoDaBanca termo = Criar();
        termo.MarcarEmVerificacao("etiqueta", Relogio());
        termo.Recusar(MotivoDeRecusaDoArquivo.PdfComSenha, Relogio()).Should().BeTrue();
        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Recusado);
        termo.MotivoDaRecusa.Should().Be(MotivoDeRecusaDoArquivo.PdfComSenha);
        termo.RecusadoEm.Should().Be(Agora);
    }

    [Fact]
    public void Recusar_Pendente_NaoAlteraSituacao()
    {
        Criar().Recusar(MotivoDeRecusaDoArquivo.PdfComSenha, Relogio()).Should().BeFalse();
    }
}
