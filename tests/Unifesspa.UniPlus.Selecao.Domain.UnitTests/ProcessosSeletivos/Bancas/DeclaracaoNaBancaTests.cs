namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class DeclaracaoNaBancaTests
{
    [Fact]
    public void DeclararSessaoELiberacao_NaFase_GravaERecusaSemAlterar()
    {
        BancaRequerida banca = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), []);
        banca.DeclararSessaoELiberacao(SessaoDaBanca.Criar("PRESENCIAL", "Sala 1", null, "banca de teste").Value, Liberacao().Value);

        SessaoDaBanca.Criar("PRESENCIAL", null, null, "banca de teste").IsFailure.Should().BeTrue();
        (banca.Sessao?.Local).Should().Be("Sala 1");
        (banca.Liberacao?.Data).Should().Be(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void DeclararSessaoELiberacao_NaEtapa_GravaEApagaDeclaracoesOmitidas()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        banca.DeclararSessaoELiberacao(SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://instituicao.example", "banca de teste").Value, Liberacao().Value);
        (banca.Sessao?.EnderecoInstitucional).Should().Be("https://instituicao.example");

        banca.DeclararSessaoELiberacao(null, null);
        (banca.Sessao?.Forma).Should().BeNull();
        (banca.Sessao?.EnderecoInstitucional).Should().BeNull();
        (banca.Liberacao?.Data).Should().BeNull();
    }
    private static Unifesspa.UniPlus.Kernel.Results.Result<LiberacaoDaDeclaracaoDeParticipacao> Liberacao() =>
        LiberacaoDaDeclaracaoDeParticipacao.Criar(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero), "banca de teste");
}
