namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PendenciasDosDados
{
    internal static DomainError? PendenciaDoDadoDeElegibilidade(ConfiguracaoDeclarada configuracao) => RegrasDosDados.ConferirDadoDeElegibilidade(configuracao, CitacoesDosFormularios.SemCatalogo, CitacoesDosFormularios.SemCatalogo);

    /// <summary>
    /// A condição de uma regra de derivação tem de citar um dado que exista no processo — coletado
    /// ou derivado (§7.3). O motor de derivação resolve os derivados em ordem, então um derivado
    /// que dependa de outro é resolúvel; o que ele não sabe fazer é resolver um dado que o processo
    /// não configura. O grafo conjunto ignora de propósito uma referência ausente (projeta só o
    /// que existe), então são estas recusas que provam a completude do vocabulário citado, antes que a
    /// aciclicidade e a ordem topológica sejam congeladas (congelamento dos parâmetros na publicação, UNI-REQ-0019).
    /// </summary>
    /// <remarks>
    /// <para>
    /// As regras dos itens e dos termos são conferidas de novo aqui, pela mesma regra da definição
    /// na gravação, porque os itens e as derivações mudam depois. O gatilho
    /// de exigência cita pelo mesmo vocabulário e caberá aqui quando passar a exigir os seus dados.
    /// </para>
    /// <para>
    /// Só as derivações que o processo grava são conferidas aqui. As que a oferta supre, inclusive o
    /// egresso pela regra do sistema, são conferidas por <see cref="RegrasDasModalidadesNaInscricao"/>,
    /// que nomeia a modalidade e segue as citações até o formulário de inscrição.
    /// </para>
    /// </remarks>
    internal static IReadOnlyList<FieldError> RecusasDeDadosCitados(ConfiguracaoDeclarada configuracao, DadosDeModalidade? dados)
    {
        HashSet<string> doProcesso = ItensECalculosDoProcesso(configuracao);
        return [.. configuracao.Coleta.RegrasDerivacao.SelectMany((derivacao, posicao) =>
            RecusasDaDerivacao(derivacao, posicao, dado => !doProcesso.Contains(dado) && !configuracao.Origem.ItemOuCalculoEnviadoSemAdocao(dado), dados))];
    }

    /// <summary>Se alguma regra de cálculo cita dado que só está em item ou cálculo que a leitura não adotou: a citação não foi conferida.</summary>
    internal static bool AlgumCalculoCitaDadoNaoLido(ConfiguracaoDeclarada configuracao)
    {
        HashSet<string> doProcesso = ItensECalculosDoProcesso(configuracao);
        return configuracao.Coleta.RegrasDerivacao.SelectMany(static derivacao => derivacao.DadosCitados)
            .Any(dado => !doProcesso.Contains(dado) && configuracao.Origem.ItemOuCalculoEnviadoSemAdocao(dado));
    }

    private static HashSet<string> ItensECalculosDoProcesso(ConfiguracaoDeclarada configuracao) =>
        new(configuracao.Coleta.Itens.Select(static campo => campo.DadoCodigo)
            .Concat(configuracao.DerivacoesEfetivas().Select(static derivacao => derivacao.CodigoDado)), StringComparer.Ordinal);

    // A cláusula conserva a posição enviada; a posição da condição dentro dela não é guardada.
    private static IEnumerable<FieldError> RecusasDaDerivacao(
        ConfiguracaoDerivacaoDado derivacao, int posicao, Func<string, bool> foraDoProcesso, DadosDeModalidade? dados) =>
        derivacao.Regras.SelectMany((regra, indice) => regra.Condicoes.OrderBy(static condicao => condicao.Clausula)
            .Where(condicao => foraDoProcesso(condicao.Dado)).DistinctBy(static condicao => (condicao.Dado, condicao.Clausula))
            .Select(condicao => new FieldError(PartesRecusadasDaColeta.DaClausulaDoCalculo(posicao, indice, condicao.Clausula),
                new DomainError(DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado,
                    $"A regra de cálculo do dado {NomeDoDado(derivacao.CodigoDado, dados)} cita um dado que o processo não coleta nem calcula. Inclua o dado citado na coleta ou retire a condição."), condicao.Dado)));

    private static string NomeDoDado(string codigo, DadosDeModalidade? dados) =>
        dados?.NomeDoDado(codigo) is { } nome ? TextoCodigoENome.Descrever(codigo, nome) : codigo;

    /// <summary>O código do formulário a que o item ou o grupo pertence, para listar os formulários em ordem ordinal; vazio sem formulário.</summary>
    private static string CodigoDoFormularioDe(ConfiguracaoDeclarada configuracao, Guid? formularioId) =>
        configuracao.Coleta.Formularios.FirstOrDefault(formulario => formulario.Id == formularioId)?.Codigo.Valor ?? string.Empty;

    /// <summary>
    /// Campo opcional que alimenta derivação, negação ou impedimento, em qualquer regra viva do processo — a regra
    /// é a de <see cref="CampoQueAlimentaRegra"/>, avaliada sobre os formulários na ordem.
    /// </summary>
    internal static IReadOnlyList<DomainError> PendenciasDeCampoOpcionalQueAlimentaRegra(ConfiguracaoDeclarada configuracao) =>
        CampoQueAlimentaRegra.Opcionais(
            configuracao.Coleta.Itens.OrderBy(f => CodigoDoFormularioDe(configuracao, f.FormularioId), StringComparer.Ordinal).ThenBy(static f => f.Ordem).Select(static f => (f.DadoCodigo, f.Obrigatoriedade.Tipo))
                .Concat(configuracao.Coleta.GruposColetados.OrderBy(g => CodigoDoFormularioDe(configuracao, g.FormularioId), StringComparer.Ordinal).ThenBy(static g => g.Ordem)
                    .SelectMany(static g => g.Subitens).Select(static f => (f.DadoCodigo, f.Obrigatoriedade.Tipo))),
            CampoQueAlimentaRegra.Dados(
                configuracao.DerivacoesEfetivas().SelectMany(static c => c.DadosCitados).Concat(DependenciasDosDerivadosDoSistemaCitados(configuracao)),
                ReferenciasVivas.CondicoesVivasComOperador(configuracao).Select(static c => (c.Dado, c.Operador)),
                configuracao.Coleta.Itens.Where(static f => f.Impedimento is not null).Select(static f => f.DadoCodigo)));

    /// <summary>Os dados de que dependem os derivados do sistema que uma regra viva do processo cita.</summary>
    internal static IEnumerable<string> DependenciasDosDerivadosDoSistemaCitados(ConfiguracaoDeclarada configuracao) =>
        ReferenciasVivas.CondicoesVivasComOperador(configuracao).Select(static c => c.Dado).Distinct(StringComparer.Ordinal)
            .SelectMany(static dado => DerivadosDoSistema.Dependencias.GetValueOrDefault(dado) ?? []);

    /// <summary>
    /// Grupo ou campo de grupo opcional que alimenta um agregado citado por regra viva do processo
    /// (<see cref="CampoQueAlimentaRegra"/>): os agregados vêm do catálogo
    /// (<paramref name="membroPorAgregado"/>), lido por quem congela o processo.
    /// </summary>
    public static IReadOnlyList<DomainError> PendenciasDeGrupoQueAlimentaAgregado(ConfiguracaoDeclarada configuracao, IReadOnlyDictionary<string, string> membroPorAgregado)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        ArgumentNullException.ThrowIfNull(membroPorAgregado);

        HashSet<string> membros = new(
            ReferenciasVivas.CondicoesVivasComOperador(configuracao).Select(static c => c.Dado).Where(membroPorAgregado.ContainsKey).Select(a => membroPorAgregado[a]),
            StringComparer.Ordinal);
        return [.. CampoQueAlimentaRegra.GruposOpcionais(
            configuracao.Coleta.GruposColetados.OrderBy(g => CodigoDoFormularioDe(configuracao, g.FormularioId), StringComparer.Ordinal).ThenBy(static g => g.Ordem)
                .Select(static g => (g.Codigo, g.Obrigatoriedade.Tipo, g.Subitens.Select(static s => (s.DadoCodigo, s.Obrigatoriedade.Tipo)))),
            membros).Except(PendenciasDeCampoOpcionalQueAlimentaRegra(configuracao))];
    }

    /// <summary>
    /// Dados geridos pelo atendimento exigem oferta; municípios do FADA exigem sua configuração.
    /// As demais opções do processo são conferidas na conferência das opções ao congelar.
    /// </summary>
    public static IReadOnlyList<DomainError> PendenciasDeDadoColetadoSemValoresOfertados(ConfiguracaoDeclarada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        return [.. configuracao.Coleta.Campos
            .Where(static dado => dado.TipoDeCampo.EhEscolha())
            .Select(dado => SemValoresOfertados(configuracao, dado)).OfType<DomainError>()];
    }

    private static DomainError? SemValoresOfertados(ConfiguracaoDeclarada configuracao, DadoColetado dado) =>
        OpcoesDoProcessoPorDado.OrigemDasOpcoes(dado) switch
        {
            OrigemValoresColeta.OpcoesDoProcesso when AtendimentoEspecializado.GereOpcoesDoDado(dado.DadoCodigo)
                && OpcoesDoProcessoPorDado.OpcoesDoProcesso(configuracao, dado.DadoCodigo).Count == 0 =>
                new DomainError(
                    "ProcessoSeletivo.DadoColetadoSemValoresOfertados",
                    $"O dado '{dado.DadoCodigo}' é coletável, mas o processo não declara nenhuma opção para ele."),
            OrigemValoresColeta.MunicipiosDoFada when configuracao.Vagas.Fada is null =>
                new DomainError(
                    "ProcessoSeletivo.DadoColetadoSemValoresOfertados",
                    $"O dado '{dado.DadoCodigo}' oferece os municípios do Fator de Atenuação das Desigualdades de Acesso (FADA), mas o processo não tem o FADA."),
            _ => null,
        };

    /// <summary>
    /// Toda condição viva que cita um campo com os municípios do FADA cita município da
    /// área informada. A conferência só alcança os campos coletados naquele momento;
    /// repeti-la na publicação cobre qualquer ordem de edição, como retirar o campo da coleta,
    /// trocar a área e recolocá-lo.
    /// </summary>
    internal static IReadOnlyList<FieldError> RecusasDeMunicipioDoFadaForaDaArea(ConfiguracaoDeclarada configuracao)
    {
        if (configuracao.Vagas.Fada is null)
        {
            return [];
        }

        return RecusasDeMunicipioDoFadaForaDaArea(configuracao, configuracao.Vagas.Fada.Municipios.Select(static municipio => municipio.CodigoIbge));
    }

    internal static IReadOnlyList<FieldError> RecusasDeMunicipioDoFadaForaDaArea(ConfiguracaoDeclarada configuracao, IEnumerable<string> codigosDeMunicipio)
    {
        HashSet<string> municipios = [.. codigosDeMunicipio];
        return [.. configuracao.Coleta.Campos.Where(dado => dado.OrigemValores == OrigemValoresColeta.MunicipiosDoFada
            && ReferenciasVivas.ReferenciaDinamicaSeriaInvalidada(configuracao, dado.DadoCodigo, municipios))
            .Select(static dado => new FieldError(LeituraDoFada.Caminho, new DomainError(
                ProcessoSeletivoErrorCodes.MunicipioDoFadaReferenciadoPorCondicaoViva,
                $"Uma condição cita, no dado {TextoCodigoENome.Descrever(dado.DadoCodigo, dado.Rotulo)}, um município fora da área do Fator de Atenuação das Desigualdades de Acesso (FADA). Inclua o município na área ou corrija a condição."), dado.DadoCodigo))];
    }

    /// <summary>
    /// O grafo de dependência conjunto (campos, dados, exigências, seções e termos condicionados, e
    /// as quatro arestas, §6) tem
    /// de ser um DAG para ser congelável: a ordem topológica total que o snapshot congela (congelamento dos parâmetros na publicação, UNI-REQ-0019)
    /// não existe se houver ciclo. A construção do grafo (<see cref="CitacoesDosFormularios.ConstruirGrafoDependencia"/>)
    /// já detecta o ciclo — aqui ela vira conferência de publicação, antes de canonicalizar.
    /// </summary>
    /// <remarks>
    /// O grafo ignora deliberadamente uma referência a dado ausente (ele projeta o que existe),
    /// então esta conferência <b>não</b> prova sozinho que todo dado citado existe — essa é uma recusa
    /// à parte (§7.3). Aqui só se garante a aciclicidade.
    /// </remarks>
    internal static IReadOnlyList<DomainError> PendenciasDoGrafoConjunto(ConfiguracaoDeclarada configuracao)
    {
        Result<GrafoDependenciaConjunta> grafo = CitacoesDosFormularios.ConstruirGrafoDependencia(configuracao);
        return [.. grafo.Errors.Select(static erro => erro.Error)];
    }
}
