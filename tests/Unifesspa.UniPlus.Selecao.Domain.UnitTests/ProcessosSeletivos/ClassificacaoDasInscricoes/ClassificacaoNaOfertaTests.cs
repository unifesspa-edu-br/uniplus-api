namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ListaDeEspera;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Um curso com duas vagas da ampla concorrência, uma de LI_EP e uma de LB_Q, que vai a LI_EP e depois à ampla concorrência.</summary>
public sealed class ClassificacaoNaOfertaTests
{
    private const int Quinta = 105;
    private const int Faltosa = 106;

    private static readonly Linha[] Linhas = [new("AC", 2), new("LI_EP", 1), new("LB_Q", 1, "LI_EP", "AC")];

    private static readonly PessoaNoCalculo LeandroComFator = Pessoa(Leandro, ComNota(700m)).PedindoOFator();
    private static readonly PessoaNoCalculo DaCotaFernanda = Pessoa(Fernanda, ComNota(800m)).Concorrendo("AC LI_EP");
    private static readonly PessoaNoCalculo DaCotaMarlene = Pessoa(Marlene, ComNota(750m)).Concorrendo("AC LI_EP");
    private static readonly PessoaNoCalculo DaCotaHelena = Pessoa(Helena, ComNota(720m)).Concorrendo("AC LI_EP");
    private static readonly PessoaNoCalculo Outras = Pessoa(Quinta, ComNota(650m));
    private static readonly PessoaNoCalculo QuemFaltou = Pessoa(Faltosa, SemResultado());

    [Fact(DisplayName = "O curso completo: nota com o Fator, posições, vagas e a pessoa eliminada no fim")]
    public void Classificar_CursoCompleto()
    {
        ClassificacaoDaOferta curso = Classificar(Linhas, QuemFaltou, Outras, DaCotaHelena, DaCotaMarlene, DaCotaFernanda, LeandroComFator);

        curso.Participacoes.Select(static p => (Numero(p.InscricaoId), p.Nota?.Valor, p.Posicao?.Posicao)).Should().Equal(
            (Leandro, 805.00m, 1), (Fernanda, 800.00m, 2), (Marlene, 750.00m, 3), (Helena, 720.00m, 4), (Quinta, 650.00m, 5), (Faltosa, null, null));
        OfertasDeTeste.Preenchidas(curso.Preenchidas).Should().Equal(
            (Leandro, "AC", "AC"), (Fernanda, "AC", "AC"), (Marlene, "LI_EP", "LI_EP"), (Helena, "LB_Q", "LI_EP"));
        curso.Vagas.Should().Equal(Completas("AC", 2), Completas("LI_EP", 1), Completas("LB_Q", 1));
        curso.Disputa.Should().BeNull();
        curso.Participacoes.Should().OnlyContain(static participacao => !participacao.EmDisputaPelaUltimaVaga && participacao.NumeroDaOpcao == 1);
        curso.Participacoes[^1].Edicoes.Comparadas.Single().Eliminacoes.Should().ContainSingle().Which.Regra.Should().Be(Falta.Regra);
    }

    [Fact(DisplayName = "No curso completo, só quem ficou sem vaga espera: quem recebeu vaga remanejada e quem foi eliminado não aparecem")]
    public void MontarListaDeEspera_CursoCompleto()
    {
        PessoaNoCalculo[] pessoas = [QuemFaltou, Outras, DaCotaHelena, DaCotaMarlene, DaCotaFernanda, LeandroComFator];
        int[] comVaga = [.. Classificar(Linhas, pessoas).Preenchidas.Select(static vaga => Numero(vaga.InscricaoId))];

        ListasDeTeste.Listas(MontarLista(comVaga, pessoas)).Should().Equal(("AC", $"{Quinta}"), ("LI_EP", ""), ("LB_Q", ""));
    }

    [Fact(DisplayName = "Quem tem vaga em outro curso não espera neste")]
    public void MontarListaDeEspera_ComVagaEmOutroCurso_NaoAparece() =>
        ListasDeTeste.Listas(MontarLista([Marlene], DaCotaFernanda, DaCotaMarlene, DaCotaHelena))
            .Should().Equal(("AC", $"{Fernanda} {Helena}"), ("LI_EP", $"{Fernanda} {Helena}"), ("LB_Q", ""));

    [Fact(DisplayName = "Sem o Fator de Leandro, a ordem e as vagas mudam")]
    public void Classificar_SemOFator_MudaAOrdemEAsVagas()
    {
        ClassificacaoDaOferta curso = Classificar(Linhas, Pessoa(Leandro, ComNota(700m)), DaCotaFernanda, DaCotaMarlene, DaCotaHelena, Outras);

        curso.Participacoes.Select(static p => Numero(p.InscricaoId)).Should().Equal(Fernanda, Marlene, Helena, Leandro, Quinta);
        OfertasDeTeste.Preenchidas(curso.Preenchidas).Should().Equal(
            (Fernanda, "AC", "AC"), (Marlene, "AC", "AC"), (Helena, "LI_EP", "LI_EP"), (Leandro, "LB_Q", "AC"));
    }

    [Fact(DisplayName = "A vaga que ninguém pode ocupar sai como sem candidato")]
    public void Classificar_SemQuemConcorra_VagaSemCandidato()
    {
        ClassificacaoDaOferta curso = Classificar(
            [new("AC", 2), new("LI_EP", 1), new("LB_Q", 1, "LI_EP")], LeandroComFator, DaCotaFernanda, DaCotaMarlene, Outras);

        curso.Vagas[^1].Should().Be(new VagasDaModalidadeNoCalculo("LB_Q", 1, 0, 1, 0, 0, null));
    }

    [Fact(DisplayName = "Iguais em tudo na última vaga: as duas ficam em disputa e o que vem depois não é calculado")]
    public void Classificar_EmpateNaUltimaVaga_MarcaADisputa()
    {
        DateOnly nascimento = new(2001, 5, 6);
        ClassificacaoDaOferta curso = Classificar([new("AC", 1), new("LI_EP", 1)],
            Pessoa(Fernanda, ComNota(700m)).Concorrendo("AC LI_EP").NascidaEm(nascimento), Pessoa(Helena, ComNota(700m)).Concorrendo("AC LI_EP").NascidaEm(nascimento));

        curso.Participacoes.Select(static p => (p.Posicao!.Posicao, p.Posicao.EmpateSemCriterio, p.EmDisputaPelaUltimaVaga)).Should().Equal((1, 1, true), (2, 1, true));
        curso.Vagas.Should().Equal(
            new VagasDaModalidadeNoCalculo("AC", 1, 0, 0, 1, 0, "AC"), new VagasDaModalidadeNoCalculo("LI_EP", 1, 0, 0, 0, 1, null));
        curso.Preenchidas.Should().BeEmpty();
        curso.Disputa!.Vagas.Should().Be(1);
    }

    [Fact(DisplayName = "O desempate usa as notas da edição escolhida e a data de nascimento")]
    public void Classificar_EmpateNaNota_DesempataPelaEdicaoUsada()
    {
        PessoaNoCalculo maiorRedacao = Pessoa(Helena, ComRedacao(900m, 650m)); // média 700,00
        PessoaNoCalculo maisVelha = Pessoa(Fernanda, ComNota(700m)).NascidaEm(new DateOnly(1980, 1, 1));
        PessoaNoCalculo maisNova = Pessoa(Marlene, ComNota(700m)).NascidaEm(new DateOnly(2005, 1, 1));

        Classificar(Linhas, maisNova, maisVelha, maiorRedacao).Participacoes.Select(static p => Numero(p.InscricaoId)).Should().Equal(Helena, Fernanda, Marlene);
    }

    [Fact(DisplayName = "O texto da participação não traz a nota nem a disputa")]
    public void ToString_SoAIdentidade() =>
        Classificar(Linhas, LeandroComFator).Participacoes.Single().ToString().Should().Be($"Inscrição {Identidade(Leandro)}");

    [Fact(DisplayName = "Quem classifica sem modalidade no curso interrompe o cálculo")]
    public void Classificar_SemModalidade_Lanca()
    {
        PessoaNoCalculo semModalidade = LeandroComFator with
        {
            Dados = LeandroComFator.Dados with { ModalidadesPorOferta = new Dictionary<Guid, IReadOnlySet<string>>() },
        };
        Action classificar = () => Classificar(Linhas, semModalidade);

        classificar.Should().Throw<InvalidOperationException>().WithMessage("*não tem modalidade*");
    }

    private static VagasDaModalidadeNoCalculo Completas(string modalidade, int vagas) => new(modalidade, vagas, vagas, 0, 0, 0, null);

    private static ClassificacaoDaOferta Classificar(Linha[] linhas, params PessoaNoCalculo[] pessoas)
    {
        (RegrasDaClassificacaoDoProcesso regras, ParticipacaoNaOferta[] participacoes, OrdemCalculada ordem) = Ordenar(linhas, pessoas);
        ConfiguracaoDistribuicaoVagas oferta = regras.Vagas.DistribuicaoVagas.Single();
        OcupacaoApurada ocupacao = ClassificacaoNaOferta.OcuparPelaPrimeiraOpcao(regras, oferta, participacoes, ordem);
        return ClassificacaoNaOferta.Classificar(regras, oferta, participacoes, ordem, ocupacao);
    }

    private static ListaDeEsperaMontada MontarLista(int[] comVaga, params PessoaNoCalculo[] pessoas)
    {
        (RegrasDaClassificacaoDoProcesso regras, ParticipacaoNaOferta[] participacoes, OrdemCalculada ordem) = Ordenar(Linhas, pessoas);
        return ClassificacaoNaOferta.MontarListaDeEspera(regras, OfertasDeTeste.Oferta, participacoes, ordem, comVaga.Select(Identidade).ToHashSet())
            .Should().BeOfType<ListaDeEsperaMontada>().Which;
    }

    private static (RegrasDaClassificacaoDoProcesso, ParticipacaoNaOferta[], OrdemCalculada) Ordenar(Linha[] linhas, PessoaNoCalculo[] pessoas)
    {
        VagasDeclaradas vagas = ComFator(OfertasDeTeste.Vagas(linhas));
        RegrasDaClassificacaoDoProcesso regras = RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), vagas);
        ParticipacaoNaOferta[] participacoes = [.. pessoas.SelectMany(pessoa => ParticipacoesDaPessoa.Calcular(regras, pessoa))];
        return (regras, participacoes, ClassificacaoNaOferta.Ordenar(regras, participacoes).Should().BeOfType<OrdemCalculada>().Which);
    }
}
