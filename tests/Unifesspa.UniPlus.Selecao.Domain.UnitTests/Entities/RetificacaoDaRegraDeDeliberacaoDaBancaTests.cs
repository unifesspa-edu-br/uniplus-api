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
        CategoriaJulgada[] categorias = banca.CandidatosAtendidos.ToArray();
        object dados = DadosQueARetificacaoNaoMuda(banca);
        banca.RetificarRegraDeDeliberacao(BancasDeTeste.Regra(5, 4));
        object atuais = DadosQueARetificacaoNaoMuda(banca);
        atuais.Should().BeEquivalentTo(dados);
        banca.CandidatosAtendidos.Should().ContainSingle().Which.Should().BeSameAs(categorias[0]);
    }

    [Fact]
    public void RetificarRegraDeDeliberacao_BancaDaEtapa_PreservaOsDemaisDados()
    {
        BancaDaEtapa banca = BancaDaEtapaComDemaisDadosDeclarados();
        object dados = DadosQueARetificacaoNaoMuda(banca);
        banca.RetificarRegraDeDeliberacao(BancasDeTeste.Regra(5, 4));
        object atuais = DadosQueARetificacaoNaoMuda(banca);
        atuais.Should().BeEquivalentTo(dados);
    }

    private static object DadosQueARetificacaoNaoMuda(object banca) => banca switch
    {
        BancaRequerida fase => new
        {
            Identificacao = (fase.Id, fase.Chave, fase.FaseCronogramaId, fase.PosicaoNoTipo, fase.Tipo),
            Categorias = fase.CandidatosAtendidos.ToArray(),
            Declaracoes = (fase.Distribuicao, fase.Sessao, fase.Liberacao, fase.ConsequenciaDaAusencia)
        },
        BancaDaEtapa etapa => new
        {
            Identificacao = (etapa.Id, etapa.Chave, etapa.EtapaProcessoId, etapa.PosicaoNoTipo, etapa.Tipo),
            Declaracoes = (etapa.Distribuicao, etapa.Sessao, etapa.Liberacao, etapa.ConsequenciaDaAusencia)
        },
        _ => throw new ArgumentException("Tipo de banca não reconhecido.", nameof(banca))
    };

    private static BancaRequerida BancaDaFaseComDemaisDadosDeclarados()
    {
        BancaRequerida banca = BancaDaFase();
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "PREFERIR_QUEM_AVALIOU", "Banca");
        banca.DeclararSessaoELiberacao(Sessao(), Liberacao());
        banca.VincularFase(Guid.CreateVersion7());
        ((IBancaDoLugar<BancaRequerida>)banca).PosicionarNoTipo(2);
        return banca;
    }

    private static BancaDaEtapa BancaDaEtapaComDemaisDadosDeclarados()
    {
        BancaDaEtapa banca = CriarBancaDaEtapa();
        banca.DeclararDistribuicaoDosCadastros(2, "MANUAL", "PREFERIR_QUEM_AVALIOU", "Banca");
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
