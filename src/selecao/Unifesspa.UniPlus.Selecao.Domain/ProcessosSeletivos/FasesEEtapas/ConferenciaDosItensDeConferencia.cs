namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

/// <summary>
/// Confere que cada item de conferência declara só modalidades da convocação que a própria banca atende. O item sem declaração vale
/// para tudo o que a banca atende e não é recusado; a banca que atende todas aceita qualquer modalidade no item. Uma causa por
/// modalidade fora da competência, na posição dela no item; as das fases saem antes das das etapas.
/// </summary>
public static class ConferenciaDosItensDeConferencia
{
    public static IReadOnlyList<FieldError> Conferir(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        return
        [
            .. cronograma.Fases.SelectMany(static (fase, posicao) => DaLista(fase.Bancas.Declaradas, FaseDeclarada.ListaDasBancasRequeridas,
                (campo, erro) => CronogramaDoProcesso.NaFase(posicao, campo, erro))),
            .. etapas.Etapas.SelectMany(static (etapa, posicao) => DaLista(etapa.Bancas.Declaradas, EtapaDeclarada.ListaDasBancas,
                (campo, erro) => EtapasDoProcesso.NaEtapa(posicao, campo, erro))),
        ];
    }

    private static IEnumerable<FieldError> DaLista(IReadOnlyList<BancaDeclarada> bancas, string lista, Func<string, DomainError, FieldError> localiza) =>
        bancas.SelectMany(banca => banca.Itens
            .Where(static item => item.Modalidades.Declarado)
            .SelectMany(item => item.Modalidades.Codigos
                .Select((codigo, posicao) => (codigo, posicao))
                .Where(par => !banca.Modalidades.Atende(par.codigo))
                .Select(par => localiza(
                    $"{lista}[{banca.Posicao}].itensDeConferencia[{item.Posicao}].modalidadesDaConvocacao[{par.posicao}]", Recusa(banca, par.codigo)))));

    private static DomainError Recusa(BancaDeclarada banca, string codigo) => new(
        BancaErrorCodes.ModalidadeDoItemForaDaCompetencia,
        $"O item de conferência da banca '{banca.Citacao}' declara a modalidade da convocação '{ModalidadesDaBanca.Citada(codigo)}', que a própria banca não atende. Selecione modalidades atendidas pela própria banca.");
}
