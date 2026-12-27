namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

using System.Text.Json;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma decisão contestada em um recurso apresentado no prazo.</summary>
internal static class DecisaoRecorridaDeTeste
{
    private static readonly DateTimeOffset PublicadoEm = BancaDeTeste.Dia(0).AddHours(12);

    internal static DecisaoContestadaNoRecurso Do(JulgamentoDeRecurso julgamento) =>
        De(julgamento.ProcessoSeletivoId, julgamento.InscricaoId, julgamento.Contestada);

    internal static DecisaoContestadaNoRecurso De(Guid processoId, Guid inscricaoId, DecisaoContestada contestada) =>
        RecursoApresentado.Criar(Prazo(processoId), new(inscricaoId, "2026000001", Guid.CreateVersion7()), new([contestada], SemRespostas()), PublicadoEm)
            .Decisoes.Single();

    private static PrazoDeRecurso Prazo(Guid processoId)
    {
        NovoAtoDoProcesso ato = new(
            Guid.CreateVersion7(), processoId, "RESULTADO", "Resultado", "1/2026", DateOnly.FromDateTime(PublicadoEm.Date), "Pessoa de Teste", "ceps",
            "processo-de-teste", Guid.CreateVersion7(), []);
        return PrazoDeRecurso.Abrir(
            AtoDoProcesso.Registrar(ato, PublicadoEm).Value!, Guid.CreateVersion7(), new(PublicadoEm, PublicadoEm, PublicadoEm.AddHours(12)));
    }

    private static ConteudoDoRecurso SemRespostas() => ConteudoDoRecurso.Criar(
        new Dictionary<string, JsonElement>(StringComparer.Ordinal),
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(StringComparer.Ordinal), []);
}
