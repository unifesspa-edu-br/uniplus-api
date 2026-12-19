namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Cruza as linhas de um arquivo de retorno com as inscrições da edição pelo CPF. Função pura: não
/// conhece o leiaute nem o banco, só as linhas já lidas e os índices cegos dos CPFs.
/// </summary>
public static class CruzamentoDasNotasComInscritos
{
    /// <param name="linhas">As linhas lidas do arquivo.</param>
    /// <param name="indicePorCpf">O índice cego de cada CPF distinto do arquivo.</param>
    /// <param name="inscritosDaEdicao">As inscrições enviadas que escolheram a edição.</param>
    public static ResultadoDoCruzamento Cruzar(
        IReadOnlyList<LinhaDeRetorno> linhas,
        IReadOnlyDictionary<string, IndiceCegoDoCpf> indicePorCpf,
        IReadOnlyList<InscritoDaEdicao> inscritosDaEdicao)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        ArgumentNullException.ThrowIfNull(indicePorCpf);
        ArgumentNullException.ThrowIfNull(inscritosDaEdicao);

        return new CruzamentoEmAndamento(inscritosDaEdicao, indicePorCpf).Cruzar(linhas);
    }

    private sealed class CruzamentoEmAndamento
    {
        private readonly Dictionary<IndiceCegoDoCpf, Guid> _inscricaoPorIndice;
        private readonly IReadOnlyDictionary<string, IndiceCegoDoCpf> _indicePorCpf;
        private readonly List<InscritoComNota> _comNota = [];
        private readonly List<ConflitoDeLinhas> _conflitos = [];
        private readonly List<LinhaSemInscritoNoCruzamento> _linhasSemInscrito = [];

        public CruzamentoEmAndamento(IReadOnlyList<InscritoDaEdicao> inscritos, IReadOnlyDictionary<string, IndiceCegoDoCpf> indicePorCpf)
        {
            _inscricaoPorIndice = inscritos.ToDictionary(static i => i.Indice, static i => i.InscricaoId);
            _indicePorCpf = indicePorCpf;
        }

        public ResultadoDoCruzamento Cruzar(IReadOnlyList<LinhaDeRetorno> linhas)
        {
            foreach (IGrouping<string, LinhaDeRetorno> grupo in linhas.GroupBy(static l => l.Cpf, StringComparer.Ordinal))
            {
                ConferirLinhasDaPessoa(grupo);
            }
            return new ResultadoDoCruzamento(_comNota,
                [.. _linhasSemInscrito.OrderBy(static l => l.NumeroDaLinha)],
                [.. _conflitos.OrderBy(static c => c.NumerosDasLinhas[0])]);
        }

        private void ConferirLinhasDaPessoa(IGrouping<string, LinhaDeRetorno> grupo)
        {
            if (!_inscricaoPorIndice.TryGetValue(_indicePorCpf[grupo.Key], out Guid inscricaoId))
            {
                string mascarado = Cpf.Mascarar(grupo.Key);
                _linhasSemInscrito.AddRange(grupo.Select(l => new LinhaSemInscritoNoCruzamento(l.NumeroDaLinha, mascarado, l.Nome, l.Sexo)));
                return;
            }
            LinhaDeRetorno[] linhas = [.. grupo];
            if (linhas.Select(static l => l.ChaveDeIgualdade).Distinct(StringComparer.Ordinal).Count() == 1)
            {
                LinhaDeRetorno linha = linhas[0];
                _comNota.Add(new InscritoComNota(inscricaoId, linha.NumeroDeInscricaoNoEnem, linha.Areas));
                return;
            }
            RegistrarConflito(inscricaoId, linhas);
        }

        private void RegistrarConflito(Guid inscricaoId, LinhaDeRetorno[] linhas)
        {
            _conflitos.Add(new ConflitoDeLinhas(inscricaoId, [.. linhas.GroupBy(static l => l.ChaveDeIgualdade, StringComparer.Ordinal)
                .Select(static grupo => grupo.MinBy(static l => l.NumeroDaLinha)!)
                .OrderBy(static l => l.NumeroDaLinha).Select(LinhaEmConflito.De)]));
        }
    }
}
