namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDosDados
{
    /// <summary>
    /// O dado que decide quem recebe o acréscimo (ADR-0142). Com inscrição própria, a citação é
    /// obrigatória; citado, o dado é booleano, campo do formulário de inscrição fora de grupo ou
    /// derivado por regra do processo, e conhecido até a fase da inscrição sem depender do que só a
    /// isenção coleta — o sistema o resolve para todo candidato. O ponto de resolução que o catálogo dá
    /// a cada dado entra no congelamento, por quem o lê.
    /// </summary>
    public static DomainError? ConferirDadoDeElegibilidade(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyDictionary<string, string> pontoResolucaoPorDado,
        IReadOnlyDictionary<string, string> membroPorAgregado)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(pontoResolucaoPorDado);
        ArgumentNullException.ThrowIfNull(membroPorAgregado);

        if (configuracao.Vagas.Fada is not { } fada || DadoDeElegibilidadeNaoLido(configuracao))
        {
            return null;
        }

        return fada.DadoElegibilidadeCodigo is not { } dado
            ? ConferirCitacaoObrigatoria(configuracao)
            : ConferirDadoCitado(configuracao, dado) ?? ConferirMomentoEmQueODadoEConhecido(configuracao, dado, pontoResolucaoPorDado, membroPorAgregado);
    }

    private static DomainError? ConferirCitacaoObrigatoria(ConfiguracaoDeclarada configuracao) =>
        configuracao.Identidade.OrigemCandidatos == OrigemCandidatos.InscricaoPropria
            ? new DomainError(
                ProcessoSeletivoErrorCodes.DadoElegibilidadeAusente,
                "O processo com inscrição própria que aplica o acréscimo precisa citar o dado que decide quem o recebe.")
            : null;

    /// <summary>
    /// Se o dado que decide o acréscimo só está em cálculo ou em item de formulário que pode ser da inscrição e que a leitura não adotou:
    /// ele não foi conferido, e o item do painel não pode aparecer cumprido.
    /// </summary>
    internal static bool DadoDeElegibilidadeNaoLido(ConfiguracaoDeclarada configuracao) =>
        configuracao.Vagas.Fada?.DadoElegibilidadeCodigo is { } dado
        && configuracao.Origem.ItemOuCalculoDaInscricaoEnviadoSemAdocao(dado)
        && ProducaoNaInscricao(configuracao, dado) is (null, null);

    private static (DadoColetado? Coletado, ConfiguracaoDerivacaoDado? Derivado) ProducaoNaInscricao(ConfiguracaoDeclarada configuracao, string dado)
    {
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        return (
            configuracao.Coleta.Itens.FirstOrDefault(f =>
                f.FormularioId is { } id && daInscricao.Contains(id) && string.Equals(f.DadoCodigo, dado, StringComparison.Ordinal)),
            configuracao.DerivacoesEfetivas().FirstOrDefault(d => string.Equals(d.CodigoDado, dado, StringComparison.Ordinal)));
    }

    private static DomainError? ConferirDadoCitado(ConfiguracaoDeclarada configuracao, string dado)
    {
        (DadoColetado? coletado, ConfiguracaoDerivacaoDado? derivado) = ProducaoNaInscricao(configuracao, dado);
        if (coletado is null && derivado is null)
        {
            return RecusaDoDadoForaDoProcesso(configuracao, dado);
        }

        return coletado is { TipoDeCampo: not TipoDeCampo.SimOuNao } || derivado is { Booleano: false }
            ? new DomainError(
                ProcessoSeletivoErrorCodes.DadoElegibilidadeNaoBooleano,
                "O dado que decide quem recebe o acréscimo precisa ser booleano.")
            : null;
    }

    // O campo de grupo repetível tem um valor por membro; o acréscimo é do candidato.
    private static DomainError RecusaDoDadoForaDoProcesso(ConfiguracaoDeclarada configuracao, string dado)
    {
        IReadOnlySet<Guid> daInscricao = configuracao.IdsDaInscricao();
        return configuracao.Coleta.Campos.Any(f => f.GrupoColetadoId is not null && f.FormularioId is { } id && daInscricao.Contains(id)
                && string.Equals(f.DadoCodigo, dado, StringComparison.Ordinal)) || configuracao.Origem.GrupoDoDadoDaInscricaoEnviadoSemAdocao(dado) is not null
            ? new DomainError(
                ProcessoSeletivoErrorCodes.DadoElegibilidadeDeMembroDeGrupo,
                "O dado que decide quem recebe o acréscimo é campo de membro de um grupo de formulário da inscrição; o acréscimo é decidido por um dado do candidato.")
            : new DomainError(
                ProcessoSeletivoErrorCodes.DadoElegibilidadeForaDoProcesso,
                "O dado que decide quem recebe o acréscimo não é campo de formulário da inscrição nem derivado pelo processo.");
    }

    // Sem formulário da inscrição na fase dele, a pendência é a da obrigatoriedade dos formulários.
    private static DomainError? ConferirMomentoEmQueODadoEConhecido(
        ConfiguracaoDeclarada configuracao,
        string dado,
        IReadOnlyDictionary<string, string> pontoResolucaoPorDado,
        IReadOnlyDictionary<string, string> membroPorAgregado)
    {
        OrdemDoCronograma ordem = OrdemDoCronograma.Do(configuracao.Cronograma.CronogramaFases);
        if (FaseDaInscricao(configuracao, ordem) is not { } faseDaInscricao)
        {
            return null;
        }

        FaseConhecida conhecida = FaseEmQueODadoFicaConhecido.Resolver(
            new OrigensDoDadoNaConfiguracaoDeclarada(configuracao, pontoResolucaoPorDado, membroPorAgregado), ordem, dado);

        return conhecida.Recusa
            ?? RecusaDoDadoConhecidoDepoisDaInscricao(ordem, conhecida, faseDaInscricao)
            ?? RecusaDoDadoSoDeFormularioFacultativo(configuracao, dado, membroPorAgregado, faseDaInscricao);
    }

    // A inscrição se completa na última fase que a coleta: ali o dado precisa estar conhecido.
    private static FaseCronograma? FaseDaInscricao(ConfiguracaoDeclarada configuracao, OrdemDoCronograma ordem) =>
        configuracao.DaInscricao()
            .Select(formulario => configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Id == formulario.FaseId))
            .OfType<FaseCronograma>()
            .Aggregate((FaseCronograma?)null, (ultima, fase) => ultima is null || ordem.Posterior(fase, ultima) ? fase : ultima);

    private static DomainError? RecusaDoDadoConhecidoDepoisDaInscricao(
        OrdemDoCronograma ordem, FaseConhecida conhecida, FaseCronograma faseDaInscricao) =>
        conhecida.Fase is { } fase && ordem.Posterior(fase, faseDaInscricao)
            ? new DomainError(
                ProcessoSeletivoErrorCodes.DadoElegibilidadeConhecidoDepoisDaInscricao,
                $"O dado que decide quem recebe o acréscimo só é conhecido na fase {fase.Citacao}, depois da inscrição.")
            : null;

    private static DomainError? RecusaDoDadoSoDeFormularioFacultativo(
        ConfiguracaoDeclarada configuracao, string dado, IReadOnlyDictionary<string, string> membroPorAgregado, FaseCronograma faseDaInscricao) =>
        SoDeFormularioQueAInscricaoNaoAlcanca(configuracao, dado, membroPorAgregado, new PontoDeUso(faseDaInscricao, null), [])
            ? new DomainError(
                ProcessoSeletivoErrorCodes.DadoElegibilidadeDaIsencao,
                "O dado que decide quem recebe o acréscimo depende do que só formulário facultativo coleta.")
            : null;

    // O dado que nenhum formulário coleta não tem resposta a alcançar: vale a das dependências dele.
    private static bool SoDeFormularioQueAInscricaoNaoAlcanca(
        ConfiguracaoDeclarada configuracao, string dado, IReadOnlyDictionary<string, string> membroPorAgregado, PontoDeUso ponto, HashSet<string> emAvaliacao)
    {
        FormularioDeclarado[] produtores = [.. FormulariosQueColetam(configuracao, dado)];
        if (produtores.Length > 0)
        {
            return !produtores.Any(produtor => AlcanceDasRespostas.Alcanca(ponto, produtor, configuracao.Cronograma.CronogramaFases));
        }

        return emAvaliacao.Add(dado)
            && FaseEfetivaDoDado.DependenciasDoDado(configuracao, dado, membroPorAgregado)
                .Any(dependencia => SoDeFormularioQueAInscricaoNaoAlcanca(configuracao, dependencia, membroPorAgregado, ponto, emAvaliacao));
    }

    private static IEnumerable<FormularioDeclarado> FormulariosQueColetam(ConfiguracaoDeclarada configuracao, string dado) =>
        configuracao.Coleta.Campos
            .Where(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal))
            .Select(campo => configuracao.Coleta.Formularios.FirstOrDefault(formulario => formulario.Id == campo.FormularioId))
            .OfType<FormularioProcesso>()
            .Select(static formulario => formulario.Declarado);
}
