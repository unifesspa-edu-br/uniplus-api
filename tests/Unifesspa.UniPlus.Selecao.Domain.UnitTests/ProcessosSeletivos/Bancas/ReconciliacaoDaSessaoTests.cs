namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class ReconciliacaoDaSessaoTests
{
    [Fact]
    public void Reconciliar_BancaDaFase_CopiaEApagaDeclaracoes()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaRequerida viva = BancaRequerida.Criar(chave, tipo, []);
        BancaRequerida declarada = BancaRequerida.Criar(chave, tipo, [], idDaBancaQueSubstitui: viva.Id);
        declarada.DeclararSessaoELiberacao(Sessao(), Liberacao());
        ReconciliacaoDasBancas.Reconciliar([viva], [declarada]);
        (viva.Sessao?.Local).Should().Be("Sala 1");
        (viva.Liberacao?.Data).Should().Be(Liberacao()?.Data);
        ReconciliacaoDasBancas.Reconciliar([viva], [BancaRequerida.Criar(chave, tipo, [], idDaBancaQueSubstitui: viva.Id)]);
        (viva.Sessao?.Local).Should().BeNull();
        (viva.Liberacao?.Data).Should().BeNull();
    }

    [Fact]
    public void Reconciliar_BancaDaEtapa_CopiaEApagaDeclaracoes()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        TipoDeBancaCopiado tipo = TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista);
        BancaDaEtapa viva = BancaDaEtapa.Criar(chave, tipo);
        BancaDaEtapa declarada = BancaDaEtapa.Criar(chave, tipo, idDaBancaQueSubstitui: viva.Id);
        declarada.DeclararSessaoELiberacao(Sessao(), Liberacao());
        ReconciliacaoDasBancas.Reconciliar([viva], [declarada]);
        (viva.Sessao?.Local).Should().Be("Sala 1");
        (viva.Liberacao?.Data).Should().Be(Liberacao()?.Data);
        ReconciliacaoDasBancas.Reconciliar([viva], [BancaDaEtapa.Criar(chave, tipo, idDaBancaQueSubstitui: viva.Id)]);
        (viva.Sessao?.Local).Should().BeNull();
        (viva.Liberacao?.Data).Should().BeNull();
    }

    private static SessaoDaBanca? Sessao() => SessaoDaBanca.Criar("PRESENCIAL", "Sala 1", null, "banca de teste").Value;

    private static LiberacaoDaDeclaracaoDeParticipacao? Liberacao() =>
        LiberacaoDaDeclaracaoDeParticipacao.Criar(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero), "banca de teste").Value;
}
