namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.InscricaoDeTeste;

public sealed class ListaDeEsperaDaInscricaoTests
{
    private static readonly Guid Segunda = Guid.CreateVersion7();
    private static RespostasAdmitidas ComPergunta => Admitidas with
    {
        OfertasDeCurso = new HashSet<Guid> { OfertaDoProcesso, Segunda },
        OpcoesDeCurso = new(2, true),
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Recusas_PrimeiraOuSegundaOpcaoEscolhida_Aceita(int ordem)
    {
        Guid escolha = ordem == 1 ? OfertaDoProcesso : Segunda;
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, escolha);

        opcoes.RecusasAoSalvar(ComPergunta).Should().BeEmpty();
        opcoes.RecusasAoEnviar(ComPergunta, null).Should().BeEmpty();
    }

    [Fact]
    public void Recusas_PerguntaDesligada_RecusaSemVerificarAlternativas()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, Guid.CreateVersion7());

        opcoes.RecusasAoSalvar(ComPergunta with { OpcoesDeCurso = new(2, false) })
            .Should().ContainSingle(e => e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaNaoPrevista);
    }

    [Fact]
    public void Recusas_CursoForaDasOpcoes_RecusaNoCampo()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, Guid.CreateVersion7());

        opcoes.RecusasAoSalvar(ComPergunta).Should().ContainSingle(e =>
            e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaForaDasOpcoes);
    }

    [Fact]
    public void Recusas_SemPrimeiraOpcao_RecusaIndicacaoNoSalvamento()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(null, Segunda, Segunda);

        opcoes.RecusasAoSalvar(ComPergunta).Select(static e => e.Error.Code).Should().Equal(InscricaoErrorCodes.ListaDeEsperaForaDasOpcoes);
        opcoes.RecusasAoEnviar(ComPergunta, null).Select(static e => e.Error.Code).Should().Equal(
            InscricaoErrorCodes.OfertaObrigatoria, InscricaoErrorCodes.SegundaOpcaoSemPrimeira);
    }

    [Fact]
    public void Recusas_TodasAsOpcoesInvalidas_SeguemOrdemCompleta()
    {
        Guid fora = Guid.CreateVersion7();
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(fora, fora, fora);
        RespostasAdmitidas semPergunta = ComPergunta with { OpcoesDeCurso = new(2, false) };

        opcoes.RecusasAoEnviar(semPergunta, null).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("ofertaCursoId", InscricaoErrorCodes.OfertaForaDoProcesso),
            ("ofertaCursoSegundaOpcaoId", InscricaoErrorCodes.SegundaOpcaoIgualAPrimeira),
            ("ofertaCursoSegundaOpcaoId", InscricaoErrorCodes.OfertaForaDoProcesso),
            ("ofertaCursoListaDeEsperaId", InscricaoErrorCodes.ListaDeEsperaNaoPrevista));
    }

    [Fact]
    public void Recusas_IndicacaoIgualAOpcaoRecusada_NaoAcrescentaRecusa()
    {
        Guid fora = Guid.CreateVersion7();
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(fora, null, fora);

        opcoes.RecusasAoEnviar(ComPergunta, null).Select(static e => e.Error.Code).Should().Equal(InscricaoErrorCodes.OfertaForaDoProcesso);
    }

    [Fact]
    public void RecusasAoEnviar_SemEscolhaDaLista_RecusaNoCampoDaLista()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda);
        opcoes.RecusasAoSalvar(ComPergunta).Should().BeEmpty();
        opcoes.RecusasAoEnviar(ComPergunta, null).Should().ContainSingle(e =>
            e.Field == "ofertaCursoListaDeEsperaId" && e.Error.Code == InscricaoErrorCodes.ListaDeEsperaObrigatoria);
    }

    [Fact]
    public void RecusasAoEnviar_SemListaNoProcesso_AceitaAusenciaDaEscolha()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda);
        opcoes.RecusasAoEnviar(ComPergunta with { OpcoesDeCurso = new(2, false) }, null).Should().BeEmpty();
    }

    [Fact]
    public void RecusasAoEnviar_SemOfertas_AceitaAusenciaDaEscolha()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(null, null);
        opcoes.RecusasAoEnviar(ComPergunta with { OfertasDeCurso = new HashSet<Guid>() }, null).Should().BeEmpty();
    }

    [Fact]
    public void RecusasAoEnviar_OpcoesIguaisAsEnviadas_DispensaEscolhaDaLista()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda);
        opcoes.RecusasAoEnviar(ComPergunta, OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RecusasAoEnviar_OpcoesAlteradas_ExigeEscolhaDaLista(int alteracao)
    {
        OpcoesDeCursoDaInscricao enviadas = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, alteracao == 3 ? Segunda : null);
        OpcoesDeCursoDaInscricao recebidas = OpcoesDeCursoDaInscricao.Reidratar(alteracao == 1 ? Segunda : OfertaDoProcesso, alteracao == 2 ? null : Segunda);
        recebidas.RecusasAoEnviar(ComPergunta, enviadas).Should().Contain(e => e.Error.Code == InscricaoErrorCodes.ListaDeEsperaObrigatoria);
    }

    [Fact]
    public void RecusasAoEnviar_SemPrimeiraComSegundaESemLista_ReuneRecusasNaOrdem()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(null, Segunda);
        opcoes.RecusasAoEnviar(ComPergunta, null).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("ofertaCursoId", InscricaoErrorCodes.OfertaObrigatoria),
            ("ofertaCursoSegundaOpcaoId", InscricaoErrorCodes.SegundaOpcaoSemPrimeira),
            ("ofertaCursoListaDeEsperaId", InscricaoErrorCodes.ListaDeEsperaObrigatoria));
    }

    [Fact]
    public void RecusasAoEnviar_PrimeiraForaDoProcessoESemLista_ReuneAsDuasRecusas()
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(Guid.CreateVersion7(), null);
        opcoes.RecusasAoEnviar(ComPergunta, null).Select(static e => e.Error.Code).Should().Equal(
            InscricaoErrorCodes.OfertaForaDoProcesso, InscricaoErrorCodes.ListaDeEsperaObrigatoria);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void AdmitidasNaVersao_PerguntaDesligadaOuOfertaRetirada_LimpaIndicacao(bool pergunta, bool mantemOferta)
    {
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, Segunda);
        RespostasAdmitidas nova = ComPergunta with { OpcoesDeCurso = new(2, pergunta), OfertasDeCurso = mantemOferta ? ComPergunta.OfertasDeCurso : new HashSet<Guid> { OfertaDoProcesso } };

        opcoes.AdmitidasNaVersao(nova).ListaDeEspera.Should().BeNull();
    }
}
