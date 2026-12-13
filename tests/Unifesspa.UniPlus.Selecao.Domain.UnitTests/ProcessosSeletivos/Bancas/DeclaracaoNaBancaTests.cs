namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;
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
        banca.DeclararSessaoELiberacao(new("PRESENCIAL", "Sala 1", null), new("2026-12-12T12:00:00Z"), "banca").Should().BeEmpty();

        banca.DeclararSessaoELiberacao(new("PRESENCIAL", null, null), new("invalida"), "banca")
            .Select(erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente, BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente);
        banca.LocalDaSessao.Should().Be("Sala 1");
        banca.DataDeLiberacaoDaDeclaracao.Should().Be(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void DeclararSessaoELiberacao_NaEtapa_GravaEApagaDeclaracoesOmitidas()
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista));
        banca.DeclararSessaoELiberacao(new("VIDEOCONFERENCIA", null, "https://instituicao.example"), new("2026-12-12T12:00:00Z"), "banca").Should().BeEmpty();
        banca.EnderecoInstitucionalDaSessao.Should().Be("https://instituicao.example");

        banca.DeclararSessaoELiberacao(null, null, "banca").Should().BeEmpty();
        banca.FormaDaSessao.Should().BeNull();
        banca.EnderecoInstitucionalDaSessao.Should().BeNull();
        banca.DataDeLiberacaoDaDeclaracao.Should().BeNull();
    }
}
