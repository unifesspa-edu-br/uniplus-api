namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.ValueObjects;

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
        ConfiguracaoDeclarada declaracao, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, IReadOnlySet<string> semConferir)
    {
        ArgumentNullException.ThrowIfNull(declaracao);
        ArgumentNullException.ThrowIfNull(catalogo);

        if (declaracao.Vagas.Fada?.DadoElegibilidadeCodigo is { } dado && semConferir.Contains(dado)) return null;

        return RegrasDosDados.ConferirDadoDeElegibilidade(declaracao,
            VocabularioDeDados.PontoResolucaoPorDado(catalogo.Values),
            VocabularioDeDados.MembroPorAgregado(catalogo.Values));
    }
}
