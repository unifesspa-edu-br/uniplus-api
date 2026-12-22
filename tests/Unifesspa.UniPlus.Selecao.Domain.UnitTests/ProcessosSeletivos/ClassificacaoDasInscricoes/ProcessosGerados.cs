namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using FsCheck;
using FsCheck.Fluent;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Gera processos de dois cursos, com poucas notas e datas de nascimento diferentes, para que os empates sejam comuns.</summary>
internal static class ProcessosGerados
{
    private static readonly string[] Codigos = ["AC", "LI_EP", "LB_Q"];
    private static readonly Guid CursoA = Identidade(1);
    private static readonly Guid CursoB = Identidade(2);

    internal static void Verificar(Func<ProcessoGerado, bool> propriedade, int execucoes = 500) =>
        Check.One(Config.QuickThrowOnFailure.WithMaxTest(execucoes), Prop.ForAll(Processos().ToArbitrary(), propriedade));

    // A oferta sem nenhuma vaga não existe: a configuração a recusa.
    private static Gen<ProcessoGerado> Processos() =>
        from linhas in Gen.CollectToArray(Codigos, LinhaDe).Where(static linhas => linhas.Any(static linha => linha.Vagas > 0))
        from opcoes in Gen.Choose(1, 2)
        from pessoas in PessoaCom(opcoes).ArrayOf()
        select new ProcessoGerado(linhas, opcoes, pessoas);

    private static Gen<Linha> LinhaDe(string modalidade) =>
        from vagas in Gen.Choose(0, 2)
        from destinos in Gen.SubListOf(Codigos.Where(codigo => codigo != modalidade))
        select new Linha(modalidade, vagas, [.. destinos]);

    private static Gen<PessoaGerada> PessoaCom(int opcoes) =>
        from nota in Gen.Elements(380m, 600m, 700m, 805m)
        from fator in Gen.Elements(false, true)
        from nascimento in Gen.Choose(1, 2)
        from noCursoA in Gen.Elements(false, true)
        from comSegunda in Gen.Elements(false, opcoes == 2)
        from modalidades in Gen.SubListOf(Codigos).Where(static codigos => codigos.Count > 0)
        select new PessoaGerada(nota, fator, nascimento, noCursoA, comSegunda, string.Join(' ', modalidades));

    /// <param name="Nota">A nota nas cinco áreas; 380 fica abaixo do corte da redação.</param>
    internal sealed record PessoaGerada(decimal Nota, bool Fator, int Nascimento, bool NoCursoA, bool ComSegunda, string Modalidades);

    internal sealed record ProcessoGerado(Linha[] Linhas, int Opcoes, PessoaGerada[] Pessoas)
    {
        internal PessoaNoCalculo[] NoCalculo => [.. Pessoas.Select(static (pessoa, indice) => Pessoa(indice + 1, ComNota(pessoa.Nota))
            .Com(Valor(pessoa.Fator)).NascidaEm(new DateOnly(2000, 1, pessoa.Nascimento)).Concorrendo(pessoa.Modalidades)
            .Escolhendo(pessoa.NoCursoA ? CursoA : CursoB, pessoa.ComSegunda ? pessoa.NoCursoA ? CursoB : CursoA : null))];

        internal ClassificacaoCalculada Classificar() => Classificar(NoCalculo);

        internal ClassificacaoCalculada Classificar(PessoaNoCalculo[] pessoas) => (ClassificacaoCalculada)ClassificacaoDoProcesso.Calcular(
            RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), ComFator(Cursos(Opcoes, Linhas, CursoA, CursoB))), pessoas);

        public override string ToString() => $"{Opcoes} :: {string.Join(" | ", Linhas.Select(static linha => $"{linha.Modalidade}={linha.Vagas}>{string.Join(',', linha.Destinos)}"))}"
            + $" :: {string.Join(" | ", Pessoas.AsEnumerable())}";
    }
}
