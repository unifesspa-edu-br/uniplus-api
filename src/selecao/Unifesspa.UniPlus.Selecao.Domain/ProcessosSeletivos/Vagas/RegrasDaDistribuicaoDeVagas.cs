namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class RegrasDaDistribuicaoDeVagas
{
    internal static Result ConferirSubstituicao(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicao,
        DadosDeModalidade dadosDeModalidade)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        IReadOnlyList<FieldError> recusas = RecusasDaSubstituicao(configuracao, distribuicao, dadosDeModalidade);
        return recusas.Count == 0 ? Result.Success() : Result.ValidationFailure(recusas);
    }

    private static IReadOnlyList<FieldError> RecusasDaSubstituicao(
        ConfiguracaoDeclarada configuracao,
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicao,
        DadosDeModalidade dadosDeModalidade)
    {
        // O corpo é só a lista de ofertas; as opções são corrigidas em outra operação.
        return [.. SemCampo(new[] { DistribuicaoVazia(distribuicao), OfertaDeCursoRepetida(distribuicao),
            HaAcaoQuandoIndeferidoDivergenteEntreOfertas(distribuicao) ? AcaoQuandoIndeferidoDivergente() : null }
            .OfType<DomainError>()),
            .. SemCampo(RegrasDasModalidadesNasOfertas.RegraDeAplicabilidadeDivergenteEntreOfertas(distribuicao)
                .Select(static recusa => recusa.Error)),
            .. RecusasDasReferenciasEOpcoes(configuracao, distribuicao, dadosDeModalidade)];
    }

    private static IEnumerable<FieldError> RecusasDasReferenciasEOpcoes(
        ConfiguracaoDeclarada configuracao, IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicao, DadosDeModalidade dados)
    {
        // Sem ofertas, a distribuição ausente já explica a falta das modalidades citadas.
        HashSet<string> codigos = [.. distribuicao.SelectMany(static oferta => oferta.Modalidades).Select(static modalidade => modalidade.Codigo)];
        DomainError? referencia = distribuicao.Count == 0 ? null : ModalidadeCitadaPorExigenciaViva(configuracao, dados, codigos);
        DomainError? opcoes = OpcoesDeCursoAcimaDasOfertas(configuracao.Vagas.OpcoesDeCurso.Numero, distribuicao.Count)
            ? ErroDeOpcoesDeCursoAcimaDasOfertas() : null;
        return SemCampo(new[] { referencia, opcoes }.OfType<DomainError>());
    }

    private static IEnumerable<FieldError> SemCampo(IEnumerable<DomainError> erros) =>
        erros.Select(static erro => new FieldError(null, erro));

    internal static Result ConferirOpcoesDeCurso(ConfiguracaoDeclarada configuracao, int? numero)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return numero is { } declarado
            ? ConferirNumeroInformado(configuracao, declarado)
            : Result.ValidationFailure([new FieldError("numero", new DomainError(
                CodigosDeValidacao.Obrigatorio, "Informe quantos cursos o candidato escolhe, 1 ou 2."))]);
    }

    private static Result ConferirNumeroInformado(ConfiguracaoDeclarada configuracao, int numero)
    {
        if (RecusaDoNumeroDeOpcoes(numero) is { } recusa)
        {
            return Result.ValidationFailure([recusa]);
        }

        return OpcoesDeCursoAcimaDasOfertas(numero, configuracao.Vagas.DistribuicaoVagas.Count)
            ? Result.ValidationFailure([new FieldError("numero", ErroDeOpcoesDeCursoAcimaDasOfertas())])
            : Result.Success();
    }

    internal static FieldError? RecusaDoNumeroDeOpcoes(int numero) =>
        numero is < 1 or > ProcessoSeletivo.MaximoDeOpcoesDeCurso
            ? new FieldError("numero", new DomainError(
                ProcessoSeletivoErrorCodes.OpcoesDeCursoInvalido,
                "O número de opções de curso deve ser 1 ou 2."))
            : null;

    private static DomainError? DistribuicaoVazia(IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicao) =>
        distribuicao.Count == 0
            ? new DomainError(
                DistribuicaoDeVagasErrorCodes.DistribuicaoVaziaNoProcesso,
                "O processo deve ter ao menos uma distribuição de vagas configurada.")
            : null;

    private static DomainError? OfertaDeCursoRepetida(IReadOnlyList<ConfiguracaoDistribuicaoVagas> distribuicao)
    {
        List<Guid> ofertasInformadas = [.. distribuicao.Select(d => d.OfertaCursoOrigemId)];
        return ofertasInformadas.Distinct().Count() != ofertasInformadas.Count
            ? new DomainError(
                DistribuicaoDeVagasErrorCodes.OfertaDeCursoDuplicada,
                "Cada oferta de curso só pode ter uma distribuição de vagas no processo.")
            : null;
    }

    private static DomainError AcaoQuandoIndeferidoDivergente() => new(
        DistribuicaoDeVagasErrorCodes.AcaoQuandoIndeferidoDivergente,
        "O mesmo código de modalidade não pode ter ações divergentes de vaga quando indeferido em ofertas distintas do processo.");

    // Todo dado cujos valores são modalidades referencia por código, então a checagem é precisa: só
    // recusa se um código hoje referenciado por condição viva deixaria de existir.
    private static DomainError? ModalidadeCitadaPorExigenciaViva(
        ConfiguracaoDeclarada configuracao, DadosDeModalidade dadosDeModalidade, HashSet<string> novosCodigos) =>
        dadosDeModalidade.Codigos.Select(dado => ReferenciasVivas.PrimeiroValorRemovido(configuracao, dado, novosCodigos))
            .FirstOrDefault(static codigo => codigo is not null) is { } codigo
            ? new DomainError(
                "ProcessoSeletivo.ModalidadeReferenciadaPorExigenciaViva",
                $"Uma condição cita a modalidade '{DescricaoDaModalidade(configuracao, codigo)}', que deixaria de ser ofertada. Procure a condição nos documentos exigidos, nos itens, grupos ou páginas do formulário, nas regras de derivação, nos critérios de desempate, nos termos exigidos, nas conferências das bancas, nas condições do público das etapas ou na homologação das inscrições e ajuste-a ou remova-a antes de redefinir a distribuição de vagas.")
            : null;

    private static string DescricaoDaModalidade(ConfiguracaoDeclarada configuracao, string codigo) =>
        ModalidadesOfertadas(configuracao).FirstOrDefault(modalidade => modalidade.Codigo == codigo)?.CodigoENome ?? codigo;

    // Só vale com distribuição gravada: sem ela a pendência é a da distribuição ausente, e com
    // ao menos uma oferta o único número que a supera é 2.
    internal static bool OpcoesDeCursoAcimaDasOfertas(int? numeroDeOpcoes, int ofertas) =>
        numeroDeOpcoes is { } numero && ofertas > 0 && ofertas < numero;

    private static DomainError ErroDeOpcoesDeCursoAcimaDasOfertas() => new(
        ProcessoSeletivoErrorCodes.OpcoesDeCursoAcimaDasOfertas,
        "Com 2 opções de curso, cadastre pelo menos dois cursos.");

    /// <summary>
    /// Aplicabilidade da concorrência dupla (Lei 14.723/2023):
    /// DERIVADA — <see langword="true"/> sse alguma modalidade selecionada em
    /// <see cref="ProcessoSeletivo.DistribuicaoVagas"/> tem
    /// <see cref="NaturezaLegalModalidade.CotaReservada"/>. Nunca um toggle
    /// livre nem um campo persistido — computada sob demanda a partir do
    /// estado corrente para nunca dessincronizar se a distribuição de vagas
    /// mudar depois de a classificação ter sido configurada.
    /// </summary>
    public static bool ConcorrenciaDuplaAplicavel(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return configuracao.Vagas.DistribuicaoVagas
            .SelectMany(d => d.Modalidades)
            .Any(m => m.NaturezaLegal == NaturezaLegalModalidade.CotaReservada);
    }

    /// <summary>As modalidades ofertadas, uma por código, na ordem do código.</summary>
    private static List<ModalidadeSelecionada> ModalidadesOfertadas(ConfiguracaoDeclarada configuracao) =>
        [.. configuracao.Vagas.DistribuicaoVagas
            .SelectMany(static d => d.Modalidades)
            .DistinctBy(static m => m.Codigo, StringComparer.Ordinal)
            .OrderBy(static m => m.Codigo, StringComparer.Ordinal)];

    private static bool HaAcaoQuandoIndeferidoDivergenteEntreOfertas(IEnumerable<ConfiguracaoDistribuicaoVagas> distribuicaoVagas) =>
        distribuicaoVagas
            .SelectMany(static d => d.Modalidades)
            .GroupBy(static m => m.Codigo, StringComparer.Ordinal)
            .Any(static grupo => grupo.Select(static m => m.AcaoQuandoIndeferido).Distinct().Count() > 1);
}
