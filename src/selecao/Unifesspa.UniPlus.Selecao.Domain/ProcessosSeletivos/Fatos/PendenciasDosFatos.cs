namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Fatos;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PendenciasDosFatos
{
    internal static DomainError? PendenciaDoFatoDeElegibilidade(ConfiguracaoDeclarada configuracao) => RegrasDosFatos.ConferirFatoDeElegibilidade(configuracao, CitacoesDosFormularios.SemCatalogo, CitacoesDosFormularios.SemCatalogo);

    /// <summary>
    /// A condição de uma regra de derivação tem de citar um fato que exista no processo — coletado
    /// ou derivado (§7.3). O motor de derivação resolve os derivados em ordem, então um derivado
    /// que dependa de outro é resolúvel; o que ele não sabe fazer é resolver um fato que o processo
    /// não configura. O grafo conjunto ignora de propósito uma referência ausente (projeta só o
    /// que existe), então é esta recusa que prova a completude do vocabulário citado, antes que a
    /// aciclicidade e a ordem topológica sejam congeladas (congelamento dos parâmetros na publicação, UNI-REQ-0019).
    /// </summary>
    /// <remarks>
    /// <para>
    /// As regras dos itens e dos termos são conferidas de novo aqui, pela mesma regra da definição
    /// (<see cref="CitacoesDosFormularios.ValidarGrafoDeFatos"/>), porque os itens e as derivações mudam depois. O gatilho
    /// de exigência cita pelo mesmo vocabulário e caberá aqui quando passar a exigir os seus fatos.
    /// </para>
    /// <para>
    /// Só as derivações que o processo grava são conferidas aqui. As que a oferta supre, inclusive o
    /// egresso pela regra do sistema, são conferidas por <see cref="RegrasDasModalidadesNaInscricao"/>,
    /// que nomeia a modalidade e segue as citações até o formulário de inscrição.
    /// </para>
    /// </remarks>
    internal static DomainError? PendenciaDeFatosCitados(ConfiguracaoDeclarada configuracao)
    {
        IReadOnlyList<ConfiguracaoDerivacaoFato> derivacoes = configuracao.DerivacoesEfetivas();
        HashSet<string> universo = new(
            configuracao.Coleta.Itens.Select(static f => f.FatoCodigo).Concat(derivacoes.Select(static d => d.CodigoFato)), StringComparer.Ordinal);

        // As regras dos itens, a exibição das seções e as condições dos termos citam o que o
        // formulário conhece; os itens e as derivações podem ter mudado depois da citação.
        return CondicaoQueCitaFatoNaoColetado(configuracao.Coleta.RegrasDerivacao, universo)
            ?? CitacoesDosFormularios.CitacaoInvalidaNosFormularios(configuracao.Cronograma.CronogramaFases, configuracao.Coleta.Formularios, [.. configuracao.Coleta.Itens], configuracao.Coleta.TermosExigidos, derivacoes, configuracao.Coleta.GruposColetados);
    }

    private static DomainError? CondicaoQueCitaFatoNaoColetado(IEnumerable<ConfiguracaoDerivacaoFato> regrasDerivacao, HashSet<string> universo) =>
        (from derivacao in regrasDerivacao
         from regra in derivacao.Regras
         from condicao in regra.Condicoes
         where !universo.Contains(condicao.Fato)
         select new DomainError(
             FatoColetadoErrorCodes.PrecondicaoCitaFatoNaoColetado,
             $"A regra de derivação do fato '{derivacao.CodigoFato}' cita '{condicao.Fato}', que este processo não coleta nem deriva.")).FirstOrDefault();

    /// <summary>O código do formulário a que o item ou o grupo pertence, para listar os formulários em ordem ordinal; vazio sem formulário.</summary>
    private static string CodigoDoFormularioDe(ConfiguracaoDeclarada configuracao, Guid? formularioId) =>
        configuracao.Coleta.Formularios.FirstOrDefault(formulario => formulario.Id == formularioId)?.Codigo.Valor ?? string.Empty;

    /// <summary>
    /// Campo opcional que alimenta derivação, negação ou impedimento, em qualquer regra viva do processo — a regra
    /// é a de <see cref="CampoQueAlimentaRegra"/>, avaliada sobre os formulários na ordem.
    /// </summary>
    internal static DomainError? PendenciaDeCampoOpcionalQueAlimentaRegra(ConfiguracaoDeclarada configuracao) =>
        CampoQueAlimentaRegra.PrimeiroOpcional(
            configuracao.Coleta.Itens.OrderBy(f => CodigoDoFormularioDe(configuracao, f.FormularioId), StringComparer.Ordinal).ThenBy(static f => f.Ordem).Select(static f => (f.FatoCodigo, f.Obrigatoriedade.Tipo))
                .Concat(configuracao.Coleta.GruposColetados.OrderBy(g => CodigoDoFormularioDe(configuracao, g.FormularioId), StringComparer.Ordinal).ThenBy(static g => g.Ordem)
                    .SelectMany(static g => g.Subitens).Select(static f => (f.FatoCodigo, f.Obrigatoriedade.Tipo))),
            CampoQueAlimentaRegra.Fatos(
                configuracao.DerivacoesEfetivas().SelectMany(static c => c.FatosCitados).Concat(DependenciasDosDerivadosDoSistemaCitados(configuracao)),
                ReferenciasVivas.CondicoesVivasComOperador(configuracao).Select(static c => (c.Fato, c.Operador)),
                configuracao.Coleta.Itens.Where(static f => f.Impedimento is not null).Select(static f => f.FatoCodigo)));

    /// <summary>Os fatos de que dependem os derivados do sistema que uma regra viva do processo cita.</summary>
    internal static IEnumerable<string> DependenciasDosDerivadosDoSistemaCitados(ConfiguracaoDeclarada configuracao) =>
        ReferenciasVivas.CondicoesVivasComOperador(configuracao).Select(static c => c.Fato).Distinct(StringComparer.Ordinal)
            .SelectMany(static fato => DerivadosDoSistema.Dependencias.GetValueOrDefault(fato) ?? []);

    /// <summary>
    /// Grupo ou campo de grupo opcional que alimenta um agregado citado por regra viva do processo
    /// (<see cref="CampoQueAlimentaRegra"/>): os agregados vêm do catálogo
    /// (<paramref name="membroPorAgregado"/>), lido por quem congela o processo.
    /// </summary>
    public static DomainError? PendenciaDeGrupoQueAlimentaAgregado(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, string> membroPorAgregado)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ArgumentNullException.ThrowIfNull(membroPorAgregado);

        HashSet<string> membros = new(
            ReferenciasVivas.CondicoesVivasComOperador(configuracao).Select(static c => c.Fato).Where(membroPorAgregado.ContainsKey).Select(a => membroPorAgregado[a]),
            StringComparer.Ordinal);
        return CampoQueAlimentaRegra.PrimeiroGrupoOpcional(
            configuracao.Coleta.GruposColetados.OrderBy(g => CodigoDoFormularioDe(configuracao, g.FormularioId), StringComparer.Ordinal).ThenBy(static g => g.Ordem)
                .Select(static g => (g.Codigo, g.Obrigatoriedade.Tipo, g.Subitens.Select(static s => (s.FatoCodigo, s.Obrigatoriedade.Tipo)))),
            membros);
    }

    /// <summary>
    /// Um fato categórico coletável cujo domínio é derivado da oferta do próprio processo
    /// (<c>CONDICAO_ATENDIMENTO</c>, <c>RECURSO_ACESSIBILIDADE</c> e o <c>TIPO_DEFICIENCIA</c> cujo campo
    /// congelou a origem do processo antes de as opções virem do cadastro) não pode ser publicado sem pelo
    /// menos um valor ofertado — obrigatório ou opcional, a pessoa candidata precisa de alguma
    /// opção para responder. Sem esta conferência, <c>DefinirFatosColetadosCommandHandler</c> aceita o
    /// vínculo (rascunho aceita configuração incompleta, de propósito) e
    /// <c>ResolvedorValoresSelecionaveisCongelados</c> congela a lista vazia — o formulário de
    /// inscrição publicado recebe um seletor sem nenhuma opção.
    /// </summary>
    internal static DomainError? PendenciaDeFatoColetadoSemValoresOfertados(ConfiguracaoDeclarada configuracao) =>
        configuracao.Coleta.Campos
            .Where(static fato => fato.TipoDeCampo.EhEscolha())
            .Where(fato => !EdicaoDoEnemForaDaClassificacaoEnem(configuracao, fato))
            .Select(fato => SemValoresOfertados(configuracao, fato))
            .FirstOrDefault(static pendencia => pendencia is not null);

    // Fora da classificação baseada em ENEM a edição não tem opções a declarar: o que se corrige é o campo ou a classificação.
    private static bool EdicaoDoEnemForaDaClassificacaoEnem(ConfiguracaoDeclarada configuracao, FatoColetado fato) =>
        string.Equals(fato.FatoCodigo, EdicaoDoEnem.Fato, StringComparison.Ordinal)
        && PendenciasDosFormularios.EdicaoDoEnemSemClassificacaoEnem(configuracao.Coleta.Campos, configuracao.Avaliacao.Classificacao) is not null;

    private static DomainError? SemValoresOfertados(ConfiguracaoDeclarada configuracao, FatoColetado fato) =>
        RegrasDasOpcoesDeclaradas.OrigemDasOpcoes(fato) switch
        {
            OrigemValoresColeta.OpcoesDoProcesso when RegrasDasOpcoesDeclaradas.OpcoesDoProcesso(configuracao, fato.FatoCodigo).Count == 0 =>
                new DomainError(
                    "ProcessoSeletivo.FatoColetadoSemValoresOfertados",
                    $"O fato '{fato.FatoCodigo}' é coletável, mas o processo não declara nenhuma opção para ele."),
            OrigemValoresColeta.MunicipiosDoFada when configuracao.Vagas.Fada is null =>
                new DomainError(
                    "ProcessoSeletivo.FatoColetadoSemValoresOfertados",
                    $"O fato '{fato.FatoCodigo}' oferece os municípios do Fator de Atenuação das Desigualdades de Acesso (FADA), mas o processo não tem o FADA."),
            _ => null,
        };

    /// <summary>
    /// Toda condição viva que cita um campo com os municípios do FADA cita município da
    /// área atual. A recusa ao redefinir o FADA só alcança os campos coletados naquele momento;
    /// conferir na publicação cobre qualquer ordem de edição, como retirar o campo da coleta,
    /// trocar a área e recolocá-lo.
    /// </summary>
    internal static DomainError? PendenciaDeMunicipioDoFadaForaDaArea(ConfiguracaoDeclarada configuracao)
    {
        if (configuracao.Vagas.Fada is null)
        {
            return null;
        }

        HashSet<string> municipios = [.. configuracao.Vagas.Fada.Municipios.Select(static m => m.CodigoIbge)];
        FatoColetado? fato = configuracao.Coleta.Campos.FirstOrDefault(f =>
            f.OrigemValores == OrigemValoresColeta.MunicipiosDoFada
            && ReferenciasVivas.ReferenciaDinamicaSeriaInvalidada(configuracao, f.FatoCodigo, municipios));
        return fato is null
            ? null
            : new DomainError(
                "ProcessoSeletivo.MunicipioDoFadaReferenciadoPorCondicaoViva",
                $"Existe condição citando, no fato '{fato.FatoCodigo}', um município fora da área do Fator de Atenuação das Desigualdades de Acesso (FADA).");
    }

    /// <summary>
    /// O grafo de dependência conjunto (campos, fatos, exigências, seções e termos condicionados, e
    /// as quatro arestas, §6) tem
    /// de ser um DAG para ser congelável: a ordem topológica total que o snapshot congela (congelamento dos parâmetros na publicação, UNI-REQ-0019)
    /// não existe se houver ciclo. A construção do grafo (<see cref="CitacoesDosFormularios.ConstruirGrafoDependencia"/>)
    /// já detecta o ciclo — aqui ela vira conferência de publicação, antes de canonicalizar.
    /// </summary>
    /// <remarks>
    /// O grafo ignora deliberadamente uma referência a fato ausente (ele projeta o que existe),
    /// então esta conferência <b>não</b> prova sozinho que todo fato citado existe — essa é uma recusa
    /// à parte (§7.3). Aqui só se garante a aciclicidade.
    /// </remarks>
    internal static DomainError? PendenciaDoGrafoConjunto(ConfiguracaoDeclarada configuracao)
    {
        Result<GrafoDependenciaConjunta> grafo = CitacoesDosFormularios.ConstruirGrafoDependencia(configuracao);
        return grafo.IsFailure ? grafo.Error : null;
    }
}
