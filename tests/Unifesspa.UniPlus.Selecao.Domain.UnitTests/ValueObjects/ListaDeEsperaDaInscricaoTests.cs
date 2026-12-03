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
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Recusas_OpcaoEscolhidaOuAusente_Aceita(int ordem)
    {
        Guid? escolha = ordem == 1 ? OfertaDoProcesso : ordem == 2 ? Segunda : null;
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(OfertaDoProcesso, Segunda, escolha);

        opcoes.RecusasAoSalvar(ComPergunta).Should().BeEmpty();
        opcoes.RecusasAoEnviar(ComPergunta).Should().BeEmpty();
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
        opcoes.RecusasAoEnviar(ComPergunta).Select(static e => e.Error.Code).Should().Equal(
            InscricaoErrorCodes.OfertaObrigatoria, InscricaoErrorCodes.SegundaOpcaoSemPrimeira);
    }

    [Fact]
    public void Recusas_TodasAsOpcoesInvalidas_SeguemOrdemCompleta()
    {
        Guid fora = Guid.CreateVersion7();
        OpcoesDeCursoDaInscricao opcoes = OpcoesDeCursoDaInscricao.Reidratar(fora, fora, fora);
        RespostasAdmitidas semPergunta = ComPergunta with { OpcoesDeCurso = new(2, false) };

        opcoes.RecusasAoEnviar(semPergunta).Select(static e => (e.Field, e.Error.Code)).Should().Equal(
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

        opcoes.RecusasAoEnviar(ComPergunta).Select(static e => e.Error.Code).Should().Equal(InscricaoErrorCodes.OfertaForaDoProcesso);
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
