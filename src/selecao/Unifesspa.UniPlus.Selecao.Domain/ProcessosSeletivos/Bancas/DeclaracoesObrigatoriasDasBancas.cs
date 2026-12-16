namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas da configuração que ainda não declaram as modalidades atendidas.</summary>
internal static class DeclaracoesObrigatoriasDasBancas
{
    internal static IEnumerable<FieldError> Conferir(ConfiguracaoDeclarada configuracao) =>
    [
        .. configuracao.Cronograma.CronogramaFases.SelectMany((fase, indice) => fase.BancasRequeridas.Select((banca, posicao) =>
            (banca, campo: $"fases[{indice}].bancasRequeridas[{posicao}]")))
            .Where(par => configuracao.Cronograma.ConferenciasDasBancas.Buscar(par.banca.Chave)?.Modalidades is not { Count: > 0 })
            .Select(static par => ModalidadesDaBanca.Obrigatoria(par.campo)),
        .. configuracao.Avaliacao.Etapas.SelectMany((etapa, indice) => etapa.Bancas.Select((banca, posicao) =>
            (banca, campo: $"etapas[{indice}].bancas[{posicao}]")))
            .Where(par => configuracao.Avaliacao.ConferenciasDasBancas.Buscar(par.banca.Chave)?.Modalidades is not { Count: > 0 })
            .Select(static par => ModalidadesDaBanca.Obrigatoria(par.campo)),
    ];
}
