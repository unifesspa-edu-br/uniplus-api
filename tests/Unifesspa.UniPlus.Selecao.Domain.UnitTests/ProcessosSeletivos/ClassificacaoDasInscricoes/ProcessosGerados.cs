namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ClassificacaoDasInscricoes;

using FsCheck;
using FsCheck.Fluent;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OcupacaoDasVagas;

using static PessoasDeTeste;
using static ProcessosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.OrdemDosCandidatos.CandidatosDeTeste;

/// <summary>Gera processos de três cursos, com poucas notas e datas de nascimento diferentes, para que os empates sejam comuns.</summary>
internal static class ProcessosGerados
{
    private static readonly string[] Codigos = ["AC", "LI_EP", "LB_Q"];
    private static readonly Guid[] Cursos = [Identidade(1), Identidade(2), Identidade(3)];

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
        from primeira in Gen.Elements(Cursos)
        from segunda in Gen.Elements(Cursos.Where(curso => opcoes == 2 && curso != primeira).Select(static curso => (Guid?)curso).Append(null))
        from esperaNaSegunda in Gen.Elements(false, true)
        from modalidades in Gen.SubListOf(Codigos).Where(static codigos => codigos.Count > 0)
        select new PessoaGerada(nota, fator, nascimento, primeira, segunda, segunda is not null && esperaNaSegunda ? segunda : primeira, string.Join(' ', modalidades));

    /// <param name="Nota">A nota nas cinco áreas; 380 fica abaixo do corte da redação.</param>
    internal sealed record PessoaGerada(decimal Nota, bool Fator, int Nascimento, Guid Primeira, Guid? Segunda, Guid? Espera, string Modalidades);

    internal sealed record ProcessoGerado(Linha[] Linhas, int Opcoes, PessoaGerada[] Pessoas)
    {
        internal PessoaNoCalculo[] NoCalculo => [.. Pessoas.Select(static (pessoa, indice) => Pessoa(indice + 1, ComNota(pessoa.Nota))
            .Com(Valor(pessoa.Fator)).NascidaEm(new DateOnly(2000, 1, pessoa.Nascimento)).Concorrendo(pessoa.Modalidades)
            .Escolhendo(pessoa.Primeira, pessoa.Segunda).EsperandoEm(pessoa.Espera))];

        internal ClassificacaoCalculada Classificar() => Classificar(NoCalculo);

        internal ClassificacaoCalculada Classificar(PessoaNoCalculo[] pessoas) => (ClassificacaoCalculada)ClassificacaoDoProcesso.Calcular(
            RegrasDaClassificacaoDoProcesso.Da(Avaliacao(Corte, Falta), ComFator(ProcessosDeTeste.Cursos(Opcoes, Linhas, Cursos))), pessoas);

        public override string ToString() => $"{Opcoes} :: {string.Join(" | ", Linhas.Select(static linha => $"{linha.Modalidade}={linha.Vagas}>{string.Join(',', linha.Destinos)}"))}"
            + $" :: {string.Join(" | ", Pessoas.AsEnumerable())}";
    }
}
