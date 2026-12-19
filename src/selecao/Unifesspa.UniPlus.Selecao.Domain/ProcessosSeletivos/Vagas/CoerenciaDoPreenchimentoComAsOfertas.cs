namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;

public static class CoerenciaDoPreenchimentoComAsOfertas
{
    public static IReadOnlyList<FieldError> Conferir(ItensAceitosDoPreenchimento preenchimento,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, bool quadroAberto)
    {
        ArgumentNullException.ThrowIfNull(preenchimento);
        ArgumentNullException.ThrowIfNull(ofertas);
        IReadOnlyList<ModalidadeSelecionada> modalidades = [.. ofertas.SelectMany(o => o.Modalidades)];
        return [.. ConferirOfertas(preenchimento, modalidades), .. ConferirCadastro(preenchimento, modalidades, ofertas, quadroAberto), .. ConferirRegime(ofertas)];
    }

    private static IEnumerable<FieldError> ConferirOfertas(ItensAceitosDoPreenchimento preenchimento, IReadOnlyList<ModalidadeSelecionada> modalidades) =>
        [.. modalidades.Select(m => m.Codigo).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal).SelectMany(c => Ausencias(preenchimento, c)),
         .. preenchimento.Ordem.Select(p => Posicao(p.Codigo, p.Indice, modalidades)).OfType<FieldError>(),
         .. preenchimento.Linhas.SelectMany(l => Linha(l, modalidades))];

    private static IEnumerable<FieldError> Ausencias(ItensAceitosDoPreenchimento preenchimento, string codigo) =>
        [.. (preenchimento.Ordem.Any(p => p.Codigo == codigo) ? Array.Empty<FieldError>() :
            [Recusa("ordemDeOcupacao", PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, $"A modalidade {codigo} é ofertada e não tem posição na ordem de ocupação.")]),
         .. (preenchimento.Linhas.Any(l => l.Codigo == codigo) ? Array.Empty<FieldError>() :
            [Recusa("quadroDeRemanejamento", PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, $"A modalidade {codigo} é ofertada e não tem linha no quadro de remanejamento.")])];

    private static FieldError? Posicao(string codigo, int indice, IReadOnlyList<ModalidadeSelecionada> modalidades) =>
        Ofertada(codigo, modalidades) ? null : Recusa($"ordemDeOcupacao[{indice}]", PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "A modalidade não é ofertada no processo.");

    private static IEnumerable<FieldError> Linha(LinhaAceita linha, IReadOnlyList<ModalidadeSelecionada> modalidades) =>
        [.. (Ofertada(linha.Codigo, modalidades) ? Array.Empty<FieldError>() :
            [Recusa($"quadroDeRemanejamento[{linha.Indice}].modalidadeCodigo", PreenchimentoDasVagasErrorCodes.ModalidadeNaoOfertada, "A modalidade não é ofertada no processo.")]),
         .. linha.Destinos.Select(d => Ofertada(d.Codigo, modalidades) ? null :
            Recusa($"quadroDeRemanejamento[{linha.Indice}].destinos[{d.Indice}]", PreenchimentoDasVagasErrorCodes.DestinoForaDoConjunto, "O destino não é modalidade ofertada no processo.")).OfType<FieldError>()];

    private static IEnumerable<FieldError> ConferirCadastro(ItensAceitosDoPreenchimento preenchimento, IReadOnlyList<ModalidadeSelecionada> modalidades,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas, bool aberto) => aberto
        ? preenchimento.Linhas.Where(l => l.Completa).Select(l => Divergencia(l, modalidades, ofertas)).OfType<FieldError>() : [];

    private static FieldError? Divergencia(LinhaAceita linha, IReadOnlyList<ModalidadeSelecionada> modalidades,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas)
    {
        ModalidadeSelecionada? modalidade = modalidades.FirstOrDefault(m => m.Codigo == linha.Codigo);
        if (modalidade is null || linha.Destinos.Any(d => !Ofertada(d.Codigo, modalidades)) || RecusadaNoRegime(linha.Codigo, ofertas)) return null;
        return linha.Destinos.Select(d => d.Codigo).SequenceEqual(LinhaDoCadastroDaModalidade.Destinos(modalidade), StringComparer.Ordinal) ? null
            : Recusa($"quadroDeRemanejamento[{linha.Indice}].destinos", PreenchimentoDasVagasErrorCodes.LinhaDivergeDoCadastroDaModalidade, "No conjunto aberto, a linha repete a regra de remanejamento da modalidade.");
    }

    public static string OpcaoDaCascataCitada { get; } = $"'{RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento.Rotulo()}'";

    private static bool OfertaExigeCascata(ConfiguracaoDistribuicaoVagas oferta) =>
        oferta.Modalidades.Any(static m => m.RegraRemanejamento == RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento);

    private static IEnumerable<FieldError> ConferirRegime(IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas) =>
        ofertas.OrderBy(o => o.OfertaCursoOrigemId).Where(o => OfertaExigeCascata(o) && !PoliticaDaDistribuicaoDeVagas.EhRegraFederal(o.RegraDistribuicao.Codigo))
            .Select(_ => Recusa("quadroDeRemanejamento", CascataDeRemanejamentoErrorCodes.ForaDoRegimeFederal,
                $"A oferta tem modalidade com a regra {OpcaoDaCascataCitada}, mas não usa regra de distribuição do ramo federal (Lei 12.711)."));

    private static bool RecusadaNoRegime(string codigo, IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas) =>
        ofertas.Any(o => !PoliticaDaDistribuicaoDeVagas.EhRegraFederal(o.RegraDistribuicao.Codigo) && o.Modalidades.Any(m => m.Codigo == codigo && m.RegraRemanejamento == Enums.RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento));

    private static bool Ofertada(string codigo, IReadOnlyList<ModalidadeSelecionada> modalidades) => modalidades.Any(m => m.Codigo == codigo);
    private static FieldError Recusa(string campo, string codigo, string mensagem) => new(campo, new DomainError(codigo, mensagem));
}
