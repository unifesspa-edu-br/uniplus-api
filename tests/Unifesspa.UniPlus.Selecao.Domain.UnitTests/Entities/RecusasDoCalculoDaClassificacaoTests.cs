namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ApoioDoCalculoDaClassificacao;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes.PessoasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

public sealed class RecusasDoCalculoDaClassificacaoTests
{
    private static readonly ClassificacaoConcluida Resultado = Concluida();
    private static readonly ClassificacaoDaOferta Oferta = Resultado.Ofertas.Single();
    private static readonly ListaDeEsperaMontada Lista = Resultado.ListasDeEspera.Single();

    [Fact(DisplayName = "Só se registra o cálculo concluído ou interrompido por empate")]
    public void Registrar_OutroResultado_Recusa() =>
        Recusa(new ResultadoDesconhecido(Resultado.Ofertas)).WithMessage("Só se registra o cálculo concluído ou interrompido por empate.*");

    [Fact(DisplayName = "O cálculo concluído não pode ter oferta com vaga não calculada")]
    public void Registrar_ConcluidaComOfertaNaoConcluida_Recusa() =>
        Recusa(Com(Oferta with { Vagas = [Oferta.Vagas[0] with { Preenchidas = 1, NaoCalculadas = 1 }] })).WithMessage("*oferta de curso não concluída*");

    [Fact(DisplayName = "O cálculo concluído precisa da lista de espera de cada oferta, sem falta nem sobra")]
    public void Registrar_ListasDeOutrasOfertas_Recusa()
    {
        Recusa(Resultado with { ListasDeEspera = [] }).WithMessage("*uma lista de espera para cada oferta*");
        Recusa(Resultado with { ListasDeEspera = [Lista, Lista with { OfertaCursoOrigemId = CursoB }] }).WithMessage("*uma lista de espera para cada oferta*");
    }

    [Theory(DisplayName = "A nota com mais de quatro casas é recusada, porque a coluna a arredondaria, e a mensagem só identifica a inscrição")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Registrar_NotaComCasasAMais_Recusa(int qual)
    {
        ParticipacaoNaClassificacao leandro = Oferta.Participacoes[0];
        NotaFinalDaOferta comValorLongo = leandro.Nota! with { Valor = 805.00001m };
        NotaFinalDaOferta semAcrescimoLongo = leandro.Nota! with { SemAcrescimo = 700.00001m };
        ParticipacaoNaClassificacao alterada = qual switch
        {
            0 => leandro with { Nota = comValorLongo },
            1 => leandro with { Nota = semAcrescimoLongo },
            2 => ComANotaDaEdicao(leandro, comValorLongo),
            _ => ComANotaDaEdicao(leandro, semAcrescimoLongo),
        };

        Recusa(Com(Oferta with { Participacoes = [alterada, .. Oferta.Participacoes.Skip(1)] }))
            .Which.Message.Should().Contain($"{Identidade(Leandro)}").And.NotContain("805").And.NotContain("700");
    }

    [Fact(DisplayName = "A mesma inscrição não pode ter duas vagas, nem em ofertas diferentes")]
    public void Registrar_DuasVagasParaAMesmaInscricao_Recusa()
    {
        ClassificacaoInterrompidaPorEmpate interrompida = Interrompida();
        ClassificacaoDaOferta cursoB = interrompida.Ofertas[1];

        Recusa(new ClassificacaoInterrompidaPorEmpate([interrompida.Ofertas[0] with { Preenchidas = cursoB.Preenchidas }, cursoB]))
            .WithMessage($"A inscrição {Identidade(Leandro)} tem mais de uma vaga.*");
    }

    [Fact(DisplayName = "A vaga e a colocação de quem não participa da oferta são recusadas, e a mensagem não diz a modalidade")]
    public void Registrar_VagaOuColocacaoSemParticipacao_Recusa()
    {
        string esperada = $"A inscrição {Identidade(9)} não participa da oferta {Oferta.OfertaCursoOrigemId}.*";

        Recusa(Com(Oferta with { Preenchidas = [Oferta.Preenchidas[0] with { InscricaoId = Identidade(9) }] })).WithMessage(esperada);
        Recusa(Resultado with { ListasDeEspera = [Lista with { Modalidades = [new("AC", [new(1, Identidade(9), null)])] }] }).WithMessage(esperada);
    }

    [Theory(DisplayName = "Quem não tem modalidade, ou tem uma que a oferta não oferece, é recusado, e a mensagem não diz a modalidade")]
    [InlineData]
    [InlineData("AC", "LI_PCD")]
    public void Registrar_ModalidadeForaDaOferta_Recusa(params string[] modalidades) =>
        Recusa(Com(Oferta with { Participacoes = [.. Oferta.Participacoes.SkipLast(1), Oferta.Participacoes[^1] with { Modalidades = modalidades }] }))
            .WithMessage($"A inscrição {Identidade(SemEdicaoValida)} não tem modalidade ou tem modalidade que a oferta não oferece.*")
            .Which.Message.Should().NotContain("LI_PCD");

    [Fact(DisplayName = "O número do cálculo começa em 1, e o instante precisa ser informado")]
    public void Registrar_NumeroOuInstanteInvalido_Recusa()
    {
        Action semNumero = static () => Registrar(Resultado, numero: 0);
        Action semInstante = static () => Registrar(Resultado, autoria: new AutoriaDoRegistro("conta-do-ceps", null, default));

        semNumero.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("numeroDoCalculo");
        semInstante.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("autoria");
    }

    private static ParticipacaoNaClassificacao ComANotaDaEdicao(ParticipacaoNaClassificacao pessoa, NotaFinalDaOferta nota) =>
        pessoa with { Edicoes = new([pessoa.Edicoes.Comparadas[0] with { Nota = nota }], pessoa.Edicoes.Usada) };

    private static ClassificacaoConcluida Com(ClassificacaoDaOferta oferta) => Resultado with { Ofertas = [oferta] };

    private static AwesomeAssertions.Specialized.ExceptionAssertions<ArgumentException> Recusa(ClassificacaoCalculada resultado)
    {
        Action registrar = () => Registrar(resultado);
        return registrar.Should().ThrowExactly<ArgumentException>();
    }

    /// <summary>Um resultado que o registro não conhece.</summary>
    private sealed record ResultadoDesconhecido(IReadOnlyList<ClassificacaoDaOferta> Ofertas) : ClassificacaoCalculada(Ofertas)
    {
        public override SituacaoDoCalculo Situacao => SituacaoDoCalculo.Concluido;
    }
}
