namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que todo assunto lê para julgar: a configuração declarada, os cadastros e as declarações do cronograma e das etapas.</summary>
internal sealed record ContextoDaConferencia(
    ConfiguracaoDeclarada Configuracao, CadastrosDaConfiguracao Cadastros, CronogramaDoProcesso Cronograma, EtapasDoProcesso Etapas)
{
    private IReadOnlyList<IReadOnlyList<string>?>? _publicosDasEtapas;
    private IReadOnlyList<DeclaracoesObrigatoriasDasBancas.Decisao>? _decisoesDasBancas;

    internal IReadOnlyList<DeclaracoesObrigatoriasDasBancas.Decisao> DecisoesDasBancas =>
        _decisoesDasBancas ??= DeclaracoesObrigatoriasDasBancas.Decisoes(Configuracao, DeclaracoesAusentes);

    internal IReadOnlyList<IReadOnlyList<string>?> PublicosDasEtapas => _publicosDasEtapas ??= CalcularPublicosDasEtapas();

    private IReadOnlyList<IReadOnlyList<string>?> CalcularPublicosDasEtapas()
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(Configuracao, Cadastros);
        return [.. Etapas.Etapas.Select(etapa => ConferenciaDasCompetenciasDasBancas.Publico(
            etapa, Configuracao.Vagas.ModalidadesOferecidas, conhecimento, Cadastros.DadosDoCandidato))];
    }

    internal PresencaDaRegraDoMomento? MomentoEnviado { get; init; }

    internal DeclaracoesMantidasAusentes DeclaracoesAusentes { get; init; } = Cadastros.DeclaracoesMantidasAusentes;

    internal static ContextoDaConferencia De(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros, DeclaracoesMantidasAusentes? ausentes = null, PresencaDaRegraDoMomento? momentoEnviado = null) =>
        new(
            configuracao,
            cadastros,
            CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem),
            EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem))
        {
            DeclaracoesAusentes = ausentes ?? cadastros.DeclaracoesMantidasAusentes,
            MomentoEnviado = momentoEnviado,
        };
}
