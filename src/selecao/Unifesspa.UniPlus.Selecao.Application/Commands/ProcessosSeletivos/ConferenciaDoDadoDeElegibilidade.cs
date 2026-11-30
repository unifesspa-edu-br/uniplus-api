namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;

/// <summary>
/// No congelamento, o dado que decide quem recebe o acréscimo é conferido com o ponto de resolução
/// que o catálogo dá a cada dado: a fase de um derivado depende da das suas dependências
/// (ADR-0142). O checklist faz a mesma conferência sem o catálogo.
/// </summary>
internal static class ConferenciaDoDadoDeElegibilidade
{
    public static DomainError? Conferir(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);

        return RegrasDosDados.ConferirDadoDeElegibilidade(processo.Declaracao(),
            VocabularioDeDados.PontoResolucaoPorDado(catalogo.Values),
            VocabularioDeDados.MembroPorAgregado(catalogo.Values));
    }
}
