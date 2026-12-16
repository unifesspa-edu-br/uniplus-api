namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class RetificacaoDaRegraDeDeliberacaoDaBancaTests
{
    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaFase_SubstituiARegra()
    {
        BancaRequerida banca = BancaDaFase();
        RegraDeDeliberacao novaRegra = BancasDeTeste.Regra(5, 4);
        banca.RetificarRegraDeDeliberacao(novaRegra);
        banca.RegraDeDeliberacao.Should().BeSameAs(novaRegra);
    }

    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaEtapa_SubstituiARegra()
    {
        BancaDaEtapa banca = CriarBancaDaEtapa();
        RegraDeDeliberacao novaRegra = BancasDeTeste.Regra(5, 4);
        banca.RetificarRegraDeDeliberacao(novaRegra);
        banca.RegraDeDeliberacao.Should().BeSameAs(novaRegra);
    }

    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaFaseSemNovaRegra_RemoveARegra()
    {
        BancaRequerida banca = BancaDaFase();
        banca.RetificarRegraDeDeliberacao(null);
        banca.RegraDeDeliberacao.Should().BeNull();
    }

    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaEtapaSemNovaRegra_RemoveARegra()
    {
        BancaDaEtapa banca = CriarBancaDaEtapa();
        banca.RetificarRegraDeDeliberacao(null);
        banca.RegraDeDeliberacao.Should().BeNull();
    }

    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaFase_PreservaOsDemaisDados()
    {
        BancaRequerida banca = BancaDaFaseComDemaisDadosDeclarados();
        var dados = new
        {
            banca.Id,
            banca.Chave,
            banca.FaseCronogramaId,
            banca.PosicaoNoTipo,
            banca.Tipo,
            Categorias = banca.CandidatosAtendidos.ToArray(),
            banca.Distribuicao,
            banca.Sessao,
            banca.Liberacao,
            banca.ConsequenciaDaAusencia
        };
        banca.RetificarRegraDeDeliberacao(BancasDeTeste.Regra(5, 4));
        var atuais = new
        {
            banca.Id,
            banca.Chave,
            banca.FaseCronogramaId,
            banca.PosicaoNoTipo,
            banca.Tipo,
            Categorias = banca.CandidatosAtendidos.ToArray(),
            banca.Distribuicao,
            banca.Sessao,
            banca.Liberacao,
            banca.ConsequenciaDaAusencia
        };
        atuais.Should().BeEquivalentTo(dados);
        banca.CandidatosAtendidos.Should().ContainSingle().Which.Should().BeSameAs(dados.Categorias[0]);
    }

    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaEtapa_PreservaOsDemaisDados()
    {
        BancaDaEtapa banca = BancaDaEtapaComDemaisDadosDeclarados();
        var dados = new
        {
            banca.Id,
            banca.Chave,
            banca.EtapaProcessoId,
            banca.PosicaoNoTipo,
            banca.Tipo,
            banca.Distribuicao,
            banca.Sessao,
            banca.Liberacao,
            banca.ConsequenciaDaAusencia
        };
        banca.RetificarRegraDeDeliberacao(BancasDeTeste.Regra(5, 4));
        var atuais = new
        {
            banca.Id,
            banca.Chave,
            banca.EtapaProcessoId,
            banca.PosicaoNoTipo,
            banca.Tipo,
            banca.Distribuicao,
            banca.Sessao,
            banca.Liberacao,
            banca.ConsequenciaDaAusencia
        };
        atuais.Should().BeEquivalentTo(dados);
    }

    private static BancaRequerida BancaDaFaseComDemaisDadosDeclarados()
    {
        BancaRequerida banca = BancaDaFase();
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "Banca");
        banca.DeclararSessaoELiberacao(Sessao(), Liberacao());
        banca.VincularFase(Guid.CreateVersion7());
        ((IBancaDoLugar<BancaRequerida>)banca).PosicionarNoTipo(2);
        return banca;
    }

    private static BancaDaEtapa BancaDaEtapaComDemaisDadosDeclarados()
    {
        BancaDaEtapa banca = CriarBancaDaEtapa();
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "Banca");
        banca.DeclararSessaoELiberacao(Sessao(), Liberacao());
        banca.VincularEtapa(Guid.CreateVersion7());
        ((IBancaDoLugar<BancaDaEtapa>)banca).PosicionarNoTipo(2);
        return banca;
    }

    private static BancaRequerida BancaDaFase() => BancaRequerida.Criar(
        ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental),
        [CategoriaJulgada.Criar(Guid.CreateVersion7(), "RENDA", "Renda")], BancasDeTeste.Regra(3, 2),
        consequenciaDaAusencia: ConsequenciaDoDescumprimento.EliminaDoProcesso);

    private static BancaDaEtapa CriarBancaDaEtapa() => BancaDaEtapa.Criar(
        ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), BancasDeTeste.Regra(3, 2),
        consequenciaDaAusencia: ConsequenciaDoDescumprimento.EliminaDoProcesso);

    private static SessaoDaBanca? Sessao() => SessaoDaBanca.Criar("PRESENCIAL", "Sala 1", null, "Banca").Value;

    private static LiberacaoDaDeclaracaoDeParticipacao? Liberacao() =>
        LiberacaoDaDeclaracaoDeParticipacao.Criar(new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero), "Banca").Value;
}
