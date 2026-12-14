namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class TermoAssinadoDaBancaRenovacaoTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void RenovarEnvio_PendenteExpirado_AtualizaSomenteTamanhoEExpiracao(int horasDesdeExpiracao)
    {
        Guid designacaoId = Guid.NewGuid();
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.Criar(designacaoId, 100, Agora.AddHours(horasDesdeExpiracao));
        TermoAssinadoDaBanca anterior = TermoAssinadoDaBanca.Criar(designacaoId, 100, Agora.AddHours(horasDesdeExpiracao));
        termo.RenovarEnvio(200, Agora.AddHours(1), Agora);
        termo.Should().BeEquivalentTo(anterior, opcoes => opcoes.Excluding(t => t.Id).Excluding(t => t.TamanhoDeclaradoBytes).Excluding(t => t.ExpiraEm));
        termo.TamanhoDeclaradoBytes.Should().Be(200);
        termo.ExpiraEm.Should().Be(Agora.AddHours(1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RenovarEnvio_SemExpiracaoOuAindaNoPrazo_Recusa(bool temExpiracao)
    {
        TermoAssinadoDaBanca termo = TermoAssinadoDaBanca.Criar(Guid.NewGuid(), 100, temExpiracao ? Agora.AddSeconds(1) : null);
        FluentActions.Invoking(() => termo.RenovarEnvio(200, Agora.AddHours(1), Agora)).Should().Throw<InvalidOperationException>();
        termo.TamanhoDeclaradoBytes.Should().Be(100);
    }

    [Theory]
    [InlineData(SituacaoDoArquivoDoCandidato.EmVerificacao)]
    [InlineData(SituacaoDoArquivoDoCandidato.Verificado)]
    [InlineData(SituacaoDoArquivoDoCandidato.Recusado)]
    public void RenovarEnvio_TermoNaoPendente_Recusa(SituacaoDoArquivoDoCandidato situacao)
    {
        TermoAssinadoDaBanca termo = CriarExpirado();
        FakeTimeProvider relogio = new(Agora.AddHours(-2));
        termo.MarcarEmVerificacao("etiqueta", relogio);
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado) { termo.Verificar(100, new string('a', 64), relogio); }
        if (situacao == SituacaoDoArquivoDoCandidato.Recusado) { termo.Recusar(MotivoDeRecusaDoArquivo.PdfComSenha, relogio); }
        FluentActions.Invoking(() => termo.RenovarEnvio(200, Agora.AddHours(1), Agora)).Should().Throw<InvalidOperationException>();
        termo.Situacao.Should().Be(situacao);
        termo.TamanhoDeclaradoBytes.Should().Be(100);
        termo.ExpiraEm.Should().Be(Agora.AddHours(-1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RenovarEnvio_TamanhoInvalido_Recusa(long tamanho)
    {
        TermoAssinadoDaBanca termo = CriarExpirado();
        FluentActions.Invoking(() => termo.RenovarEnvio(tamanho, Agora.AddHours(1), Agora)).Should().Throw<ArgumentOutOfRangeException>();
        termo.TamanhoDeclaradoBytes.Should().Be(100);
        termo.ExpiraEm.Should().Be(Agora.AddHours(-1));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void RenovarEnvio_NovaExpiracaoNaoPosterior_Recusa(int segundos)
    {
        TermoAssinadoDaBanca termo = CriarExpirado();
        FluentActions.Invoking(() => termo.RenovarEnvio(200, Agora.AddSeconds(segundos), Agora)).Should().Throw<ArgumentException>();
        termo.TamanhoDeclaradoBytes.Should().Be(100);
        termo.ExpiraEm.Should().Be(Agora.AddHours(-1));
    }

    [Fact]
    public void MarcarEmVerificacao_AposRenovacao_AceitaEnvio()
    {
        TermoAssinadoDaBanca termo = CriarExpirado();
        termo.RenovarEnvio(200, Agora.AddHours(1), Agora);
        termo.MarcarEmVerificacao("etiqueta", new FakeTimeProvider(Agora)).Should().BeTrue();
        termo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.EmVerificacao);
    }

    private static TermoAssinadoDaBanca CriarExpirado() => TermoAssinadoDaBanca.Criar(Guid.NewGuid(), 100, Agora.AddHours(-1));
}
