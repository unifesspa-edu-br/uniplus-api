namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;

public static class CoerenciaDoPreenchimentoComAsOfertas
{
    public static IReadOnlyList<FieldError> Conferir(PreenchimentoDasVagas preenchimento,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, bool quadroAberto)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);
        ArgumentNullException.ThrowIfNull(ofertas);
        IReadOnlyList<ModalidadeSelecionada> modalidades = [.. ofertas.SelectMany(o => o.Modalidades).OrderBy(m => m.Codigo, StringComparer.Ordinal)];
        return [.. ConferirOfertas(preenchimento, modalidades), .. ConferirCadastro(preenchimento, modalidades, ofertas, quadroAberto), .. ConferirRegime(ofertas)];
    }

    private static IEnumerable<FieldError> ConferirOfertas(PreenchimentoDasVagas preenchimento, IReadOnlyList<ModalidadeSelecionada> modalidades) =>
        [.. modalidades.Select(m => m.Codigo).Distinct(StringComparer.Ordinal).SelectMany(c => Ausencias(preenchimento, c)),
         .. preenchimento.OrdemDeOcupacao.Select((p, i) => Posicao(p.ModalidadeCodigo, i, modalidades)).OfType<FieldError>(),
         .. preenchimento.Linhas.SelectMany((l, i) => Linha(l, i, modalidades))];

    private static IEnumerable<FieldError> Ausencias(PreenchimentoDasVagas preenchimento, string codigo) =>
        [.. (preenchimento.OrdemDeOcupacao.Any(p => p.ModalidadeCodigo == codigo) ? Array.Empty<FieldError>() :
            [Recusa("ordemDeOcupacao", PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, $"A modalidade {codigo} é ofertada e não tem posição na ordem de ocupação.")]),
         .. (preenchimento.Linhas.Any(l => l.ModalidadeCodigo == codigo) ? Array.Empty<FieldError>() :
            [Recusa("quadroDeRemanejamento", PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, $"A modalidade {codigo} é ofertada e não tem linha no quadro de remanejamento.")])];

    private static FieldError? Posicao(string codigo, int indice, IReadOnlyList<ModalidadeSelecionada> modalidades) =>
        Ofertada(codigo, modalidades) ? null : Recusa($"ordemDeOcupacao[{indice}]", PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "A modalidade não é ofertada no processo.");

    private static IEnumerable<FieldError> Linha(LinhaDeRemanejamento linha, int indice, IReadOnlyList<ModalidadeSelecionada> modalidades) =>
        [.. (Ofertada(linha.ModalidadeCodigo, modalidades) ? Array.Empty<FieldError>() :
            [Recusa($"quadroDeRemanejamento[{indice}].modalidadeCodigo", PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "A modalidade não é ofertada no processo.")]),
         .. linha.Destinos.Select((d, i) => Ofertada(d.ModalidadeCodigo, modalidades) ? null :
            Recusa($"quadroDeRemanejamento[{indice}].destinos[{i}]", PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, "O destino não é modalidade ofertada no processo.")).OfType<FieldError>()];

    private static IEnumerable<FieldError> ConferirCadastro(PreenchimentoDasVagas preenchimento, IReadOnlyList<ModalidadeSelecionada> modalidades,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, bool aberto) => aberto
        ? preenchimento.Linhas.Select((l, i) => Divergencia(l, i, modalidades, ofertas)).OfType<FieldError>() : [];

    private static FieldError? Divergencia(LinhaDeRemanejamento linha, int indice, IReadOnlyList<ModalidadeSelecionada> modalidades,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas)
    {
        ModalidadeSelecionada? modalidade = modalidades.FirstOrDefault(m => m.Codigo == linha.ModalidadeCodigo);
        if (modalidade is null || linha.Destinos.Any(d => !Ofertada(d.ModalidadeCodigo, modalidades)) || RecusadaNoRegime(linha.ModalidadeCodigo, ofertas)) return null;
        return linha.Destinos.Select(d => d.ModalidadeCodigo).SequenceEqual(LinhaDoCadastroDaModalidade.Destinos(modalidade), StringComparer.Ordinal) ? null
            : Recusa($"quadroDeRemanejamento[{indice}].destinos", PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade, "No conjunto aberto, a linha repete a regra de remanejamento da modalidade.");
    }

    private static IEnumerable<FieldError> ConferirRegime(IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas) =>
        ofertas.OrderBy(o => o.OfertaCursoOrigemId).Where(o => CoberturaDaCascata.OfertaExigeCascata(o) && CoberturaDaCascata.OfertaForaDoRegimeFederal(o))
            .Select(_ => Recusa("quadroDeRemanejamento", CascataDeRemanejamentoErrorCodes.ForaDoRegimeFederal,
                $"A oferta tem modalidade com a regra {CoberturaDaCascata.OpcaoDaCascataCitada}, mas não usa regra de distribuição do ramo federal (Lei 12.711)."));

    private static bool RecusadaNoRegime(string codigo, IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas) =>
        ofertas.Any(o => CoberturaDaCascata.OfertaForaDoRegimeFederal(o) && o.Modalidades.Any(m => m.Codigo == codigo && m.RegraRemanejamento == Enums.RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento));

    private static bool Ofertada(string codigo, IReadOnlyList<ModalidadeSelecionada> modalidades) => modalidades.Any(m => m.Codigo == codigo);
    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
