namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Pessoas candidatas fictícias, identificadas por número, que escolhem o curso de <see cref="OfertasDeTeste.Oferta"/> e pedem ou não o Fator.
/// </summary>
internal static class PessoasDeTeste
{
    internal const int Leandro = 101;
    internal const int Fernanda = 102;
    internal const int Marlene = 103;
    internal const int Helena = 104;

    internal const string DadoDoFator = "SOLICITA_FATOR_ATENUACAO";

    // Na ordem de CandidatosDeTeste.AreasDoEdital: redação, linguagens, matemática, ciências da natureza e ciências humanas.
    internal static readonly decimal[] PesosIguais = [2m, 2m, 2m, 2m, 2m];

    /// <summary>Quem escolhe só a 1ª opção e concorre na ampla concorrência, com as edições dadas.</summary>
    internal static PessoaNoCalculo Pessoa(int numero, params EdicaoDoEnemNaOferta[] edicoes) => new(
        new(CandidatosDeTeste.Identidade(numero), $"{numero:D8}", OpcoesDeCursoDaInscricao.Reidratar(OfertasDeTeste.Oferta, null),
            Modalidades(OfertasDeTeste.Oferta, "AC"), [.. edicoes.Select(static edicao => edicao.Edicao)], new DateOnly(2000, 1, 1).AddDays(numero),
            new Dictionary<string, DadoResolvido> { [DadoDoFator] = DadoResolvido.NaoInformado() }),
        new Dictionary<Guid, IReadOnlyList<EdicaoDoEnemNaOferta>> { [OfertasDeTeste.Oferta] = edicoes });

    internal static PessoaNoCalculo Com(this PessoaNoCalculo pessoa, DadoResolvido? fator) => pessoa with
    {
        Dados = pessoa.Dados with
        {
            Dados = fator is null ? new Dictionary<string, DadoResolvido>() : new Dictionary<string, DadoResolvido> { [DadoDoFator] = fator },
        },
    };

    internal static PessoaNoCalculo PedindoOFator(this PessoaNoCalculo pessoa) => pessoa.Com(CandidatosDeTeste.Valor(true));

    internal static PessoaNoCalculo NascidaEm(this PessoaNoCalculo pessoa, DateOnly? data) => pessoa with { Dados = pessoa.Dados with { DataDeNascimento = data } };

    /// <summary>Troca as modalidades, separadas por espaço, em que a pessoa concorre em todos os cursos que escolheu.</summary>
    internal static PessoaNoCalculo Concorrendo(this PessoaNoCalculo pessoa, string modalidades) => pessoa with
    {
        Dados = pessoa.Dados with
        {
            ModalidadesPorOferta = pessoa.Dados.ModalidadesPorOferta.Keys.ToDictionary(static oferta => oferta, _ => (IReadOnlySet<string>)Conjunto(modalidades)),
        },
    };

    /// <summary>Muda a pessoa para outros cursos, com as mesmas edições em cada um.</summary>
    internal static PessoaNoCalculo Escolhendo(this PessoaNoCalculo pessoa, Guid primeira, Guid? segunda = null)
    {
        IReadOnlyList<EdicaoDoEnemNaOferta> edicoes = pessoa.EdicoesPorOferta.Values.First();
        return pessoa.Escolhendo((primeira, edicoes), segunda is { } outra ? (outra, edicoes) : null);
    }

    /// <summary>Muda a pessoa para outros cursos, cada um com a média pelos seus pesos.</summary>
    internal static PessoaNoCalculo Escolhendo(
        this PessoaNoCalculo pessoa, (Guid Oferta, IReadOnlyList<EdicaoDoEnemNaOferta> Edicoes) primeira, (Guid Oferta, IReadOnlyList<EdicaoDoEnemNaOferta> Edicoes)? segunda)
    {
        (Guid Oferta, IReadOnlyList<EdicaoDoEnemNaOferta> Edicoes)[] cursos = segunda is { } outra ? [primeira, outra] : [primeira];
        IReadOnlySet<string> modalidades = pessoa.Dados.ModalidadesPorOferta.Values.First();
        return new(
            pessoa.Dados with
            {
                Opcoes = OpcoesDeCursoDaInscricao.Reidratar(primeira.Oferta, segunda?.Oferta),
                ModalidadesPorOferta = cursos.ToDictionary(static curso => curso.Oferta, _ => modalidades),
                Edicoes = [.. primeira.Edicoes.Select(static edicao => edicao.Edicao)],
            },
            cursos.ToDictionary(static curso => curso.Oferta, static curso => curso.Edicoes));
    }

    /// <summary>Indica o curso em cuja lista de espera a pessoa fica.</summary>
    internal static PessoaNoCalculo EsperandoEm(this PessoaNoCalculo pessoa, Guid? curso) => pessoa with
    {
        Dados = pessoa.Dados with { Opcoes = OpcoesDeCursoDaInscricao.Reidratar(pessoa.Dados.Opcoes.Primeira, pessoa.Dados.Opcoes.Segunda, curso) },
    };

    /// <summary>A mesma nota nas cinco áreas: a média é a própria nota.</summary>
    internal static EdicaoDoEnemNaOferta ComNota(decimal nota, int ano = 2025) => ComNotas(PesosIguais, [nota, nota, nota, nota, nota], ano);

    /// <summary>A nota de redação dada, e a mesma nota nas outras quatro áreas.</summary>
    internal static EdicaoDoEnemNaOferta ComRedacao(decimal redacao, decimal demais, int ano = 2025) =>
        ComNotas(PesosIguais, [redacao, demais, demais, demais, demais], ano);

    internal static EdicaoDoEnemNaOferta ComNotas(decimal[] pesos, decimal[] notas, int ano = 2025) => new(
        Edicao(ano), EvidenciaDoRetornoDoInep.ComResultado(ano), new(pesos.Zip(notas, static (peso, nota) => peso * nota).Sum(), pesos.Sum()),
        [.. CandidatosDeTeste.AreasDoEdital.Zip(notas, static (area, nota) => new AreaDaAvaliacao(area, nota, SituacaoDaProvaNoEnem.Presente))]);

    /// <summary>Quem faltou à Redação, que fica com zero, e tem a mesma nota nas outras quatro áreas.</summary>
    internal static EdicaoDoEnemNaOferta FaltandoARedacao(int ano = 2025, decimal demais = 475m)
    {
        EdicaoDoEnemNaOferta comZero = ComRedacao(0m, demais, ano);
        return new(comZero.Edicao, comZero.Retorno, comZero.Media,
            [.. comZero.Areas.Select(static area => area.AreaCodigo == AreaDoEnem.Redacao ? area with { Situacao = SituacaoDaProvaNoEnem.Ausente } : area)]);
    }

    internal static EdicaoDoEnemNaOferta SemResultado(int ano = 2025) => new(Edicao(ano), EvidenciaDoRetornoDoInep.SemResultado(ano), null, []);

    private static EdicaoDoEnemDaNota Edicao(int ano) => EdicaoDoEnemDaNota.De($"{ano}");

    private static Dictionary<Guid, IReadOnlySet<string>> Modalidades(Guid oferta, string modalidades) => new() { [oferta] = Conjunto(modalidades) };

    private static HashSet<string> Conjunto(string modalidades) => modalidades.Split(' ').ToHashSet(StringComparer.Ordinal);
}
