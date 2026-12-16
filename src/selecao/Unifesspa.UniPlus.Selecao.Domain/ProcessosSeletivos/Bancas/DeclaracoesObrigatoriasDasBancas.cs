namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>As bancas da configuração que ainda não declaram as modalidades atendidas.</summary>
internal static class DeclaracoesObrigatoriasDasBancas
{
    internal static IEnumerable<FieldError> Conferir(ConfiguracaoDeclarada configuracao, DeclaracoesAusentesEmFasesProtegidas? ausentes = null) =>
    [
        .. configuracao.Cronograma.CronogramaFases.SelectMany((fase, indice) => fase.BancasRequeridas.Select((banca, posicao) =>
            (fase, banca, campo: $"fases[{indice}].{FaseDeclarada.ListaDasBancasRequeridas}[{posicao}]")))
            .Where(par => Obrigatoria(configuracao.Cronograma.ConferenciasDasBancas.Buscar(par.banca.Chave)?.Modalidades,
                ausentes?.ModalidadesDaBancaDaFase(par.fase.Chave, par.banca.Chave) == true))
            .Select(static par => ModalidadesDaBanca.Obrigatoria(par.campo)),
        .. configuracao.Avaliacao.Etapas.SelectMany((etapa, indice) => etapa.Bancas.Select((banca, posicao) =>
            (etapa, banca, campo: $"etapas[{indice}].{EtapaDeclarada.ListaDasBancas}[{posicao}]")))
            .Where(par => Obrigatoria(configuracao.Avaliacao.ConferenciasDasBancas.Buscar(par.banca.Chave)?.Modalidades,
                ausentes?.ModalidadesDaBancaDaEtapa(par.etapa.Chave, par.banca.Chave) == true))
            .Select(static par => ModalidadesDaBanca.Obrigatoria(par.campo)),
    ];

    private static bool Obrigatoria(IReadOnlyList<ModalidadeDaConvocacaoCopiada>? modalidades, bool protegida) =>
        modalidades is not { Count: > 0 } && !(modalidades is null && protegida);
}
