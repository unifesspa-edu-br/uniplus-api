namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Enums;

using Kernel.Domain.Cidades;
using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;

using ValoresDoCampo = System.Collections.Generic.IReadOnlyList<Unifesspa.UniPlus.Selecao.Application.Abstractions.ValorDominioDeclaradoCongelado>;

/// <summary>
/// Resolve, para cada <see cref="DadoColetado"/> do processo, os valores que o candidato pode
/// escolher (UNI-REQ-0072) — a chave que falta hoje no envelope público: <c>dadosColetados[]</c>
/// carrega rótulo/tipo de campo/obrigatoriedade, mas nada sobre QUAIS
/// valores o seletor oferece.
/// </summary>
/// <remarks>
/// <para>
/// Uma entrada por <see cref="DadoColetado"/>, sempre — não só pelos de seleção. Para
/// <c>SIM_OU_NAO</c>/<c>NUMERO</c> o valor é <see langword="null"/> (a mesma correspondência de
/// <c>SerializarDadosColetados</c>); para <c>ESCOLHA_UNICA</c>/<c>ESCOLHA_MULTIPLA</c> é a lista
/// — possivelmente vazia, nunca ausente. É este dicionário completo, e não um parcial só com os
/// dados de seleção, que o decoder reproduz ao reidratar, então o encoder trata os dois
/// caminhos (publicação nova e retificação) pela MESMA forma.
/// </para>
/// <para>
/// Origens para o valor de um dado categórico coletado (UNI-REQ-0072, ADR-0136). O
/// catálogo de fonte GLOBAL (COR_RACA, SEXO, NACIONALIDADE — <c>ValoresDominioDeclarados</c>) é
/// filtrado: entram os valores ativos e os desativados que uma condição do processo já cita, porque
/// desativar recusa só vínculo novo (ADR-0136). Para as demais, decide a origem copiada para o
/// campo coletado (<c>ProcessoSeletivo.OrigemDasOpcoes</c>), a mesma que o agregado confere na
/// publicação: as opções do PRÓPRIO processo, pela mesma leitura que valida predicado
/// (<c>ProcessoSeletivo.OpcoesDoProcesso</c>); ou os municípios do FADA, com o código
/// IBGE como valor, "Município/UF" como rótulo e a ordem alfabética de nome de
/// <c>VocabularioDeDados.MunicipiosDoFada</c>; ou os municípios da prova presencial, na ordem declarada.
/// </para>
/// <para>
/// Não faz I/O próprio — recebe o catálogo já lido UMA vez pelo handler, o mesmo
/// compartilhado com a conferência de coletabilidade e o resolvedor de metadado de dado.
/// </para>
/// </remarks>
internal static class ResolvedorValoresSelecionaveisCongelados
{
    private static readonly IReadOnlySet<string> NenhumDadoExcluido = new HashSet<string>(StringComparer.Ordinal);

    public static Result<IReadOnlyDictionary<string, ValoresDoCampo?>> Resolver(
        ProcessoSeletivo processo,
        IReadOnlyDictionary<string, DadoCandidatoView> catalogo) =>
        Resolver(processo, catalogo, NenhumDadoExcluido);

    /// <summary>
    /// Resolve os campos do processo, menos os dos dados excluídos (os que o catálogo deixou de aceitar, recusados pela
    /// conferência de coletabilidade). A recusa de cada campo que não resolve é acumulada, na ordem do documento, e depois
    /// vêm as respostas fora das opções, conferidas sobre os campos que resolveram.
    /// </summary>
    internal static Result<IReadOnlyDictionary<string, ValoresDoCampo?>> Resolver(
        ProcessoSeletivo processo,
        IReadOnlyDictionary<string, DadoCandidatoView> catalogo,
        IReadOnlySet<string> dadosExcluidos)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(dadosExcluidos);

        IReadOnlyDictionary<string, string> caminhos = ItensDoFormularioNoDocumento.CaminhosPorDado(processo);
        CamposResolvidos campos = new ResolucaoDosCampos(processo, catalogo, caminhos).ResolverTodos(dadosExcluidos);
        IReadOnlyList<FieldError> recusas = [.. campos.Recusas, .. RespostasForaDasOpcoes(processo, campos.Valores, caminhos)];

        return recusas.Count > 0
            ? Result<IReadOnlyDictionary<string, ValoresDoCampo?>>.ValidationFailure(recusas)
            : Result<IReadOnlyDictionary<string, ValoresDoCampo?>>.Success(campos.Valores);
    }

    /// <summary>
    /// Toda resposta de um campo que forma as opções de outro precisa ser opção desse outro. As
    /// opções que o processo declara podem mudar depois de os campos serem definidos, e é aqui que
    /// as ofertas dos dois campos congelam juntas. Confere os campos que resolveram, na ordem do documento, e aponta as
    /// restrições do campo que forma as opções.
    /// </summary>
    private static IEnumerable<FieldError> RespostasForaDasOpcoes(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, ValoresDoCampo?> valoresPorDado, IReadOnlyDictionary<string, string> caminhos) =>
        ItensDoFormularioNoDocumento.EmOrdemDoDocumento(processo).Select(static c => c.Item)
            .Where(alvo => valoresPorDado.ContainsKey(alvo.DadoCodigo))
            .SelectMany(alvo => alvo.Restricoes.OfType<OpcoesDasRespostas>().Take(1)
                .SelectMany(respostas => FontesForaDasOpcoes(alvo, respostas, valoresPorDado, $"{caminhos[alvo.DadoCodigo]}.restricoes")));

    private static IEnumerable<FieldError> FontesForaDasOpcoes(
        DadoColetado alvo, OpcoesDasRespostas respostas, IReadOnlyDictionary<string, ValoresDoCampo?> valoresPorDado, string campo)
    {
        HashSet<string> oferta = [.. (valoresPorDado[alvo.DadoCodigo] ?? []).Select(static v => v.Codigo)];

        return respostas.Dados
            .Where(f => valoresPorDado.GetValueOrDefault(f) is { } daFonte && daFonte.Any(v => !oferta.Contains(v.Codigo)))
            .Select(fonte => new FieldError(campo, new DomainError(
                ItemFormularioErrorCodes.OpcoesDeOutroDominio,
                $"As opções do campo '{fonte}' formam as opções do campo '{alvo.DadoCodigo}', mas nem todas são opções dele.")));
    }

    private sealed record CamposResolvidos(IReadOnlyDictionary<string, ValoresDoCampo?> Valores, IReadOnlyList<FieldError> Recusas);

    /// <summary>
    /// Os valores de cada campo do processo, resolvidos sobre o catálogo lido uma vez. A recusa de cada campo é acumulada no
    /// <c>dadoCodigo</c> do campo no documento, e o dado que o catálogo não resolve é defeito de quem chamou, não do processo.
    /// </summary>
    private sealed class ResolucaoDosCampos(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, IReadOnlyDictionary<string, string> caminhos)
    {
        private readonly IReadOnlySet<(string Dado, string Valor)> _valoresCitados = ReferenciasVivas.Vinculos(processo.Declaracao()).Valores;

        public CamposResolvidos ResolverTodos(IReadOnlySet<string> dadosExcluidos)
        {
            Dictionary<string, ValoresDoCampo?> resolvidos = new(StringComparer.Ordinal);
            List<FieldError> recusas = [];
            foreach (DadoColetado dado in ItensDoFormularioNoDocumento.EmOrdemDoDocumento(processo).Select(static c => c.Item).Where(f => !dadosExcluidos.Contains(f.DadoCodigo)))
            {
                Result<ValoresDoCampo?> doCampo = ResolverCampo(dado);
                recusas.AddRange(doCampo.Errors);
                if (doCampo.IsSuccess)
                {
                    resolvidos[dado.DadoCodigo] = doCampo.Value;
                }
            }

            return new CamposResolvidos(resolvidos, recusas);
        }

        private Result<ValoresDoCampo?> ResolverCampo(DadoColetado dado)
        {
            if (!dado.TipoDeCampo.EhEscolha())
            {
                return Result<ValoresDoCampo?>.Success(null);
            }

            Result<ValoresDoCampo> origem = ResolverOrigemDosValores(dado, NoCatalogo(dado));

            return origem.IsFailure
                ? Result<ValoresDoCampo?>.ValidationFailure([new FieldError($"{caminhos[dado.DadoCodigo]}.dadoCodigo", origem.Error!)])
                : Result<ValoresDoCampo?>.Success(origem.Value);
        }

        // Inalcançável em uso normal: a conferência de coletabilidade já recusou, no mesmo congelamento e sobre o MESMO catálogo,
        // o dado coletado que não resolve. Chegar aqui sem resolver seria os dois passos operando sobre catálogos diferentes.
        private DadoCandidatoView NoCatalogo(DadoColetado dado) =>
            catalogo.TryGetValue(dado.DadoCodigo, out DadoCandidatoView? dadoNoCatalogo)
                ? dadoNoCatalogo
                : throw new InvalidOperationException(
                    $"O dado coletado '{dado.DadoCodigo}' não resolve no catálogo — a conferência de coletabilidade deveria tê-lo recusado antes deste ponto.");

        // A origem é a copiada para o campo, a mesma que o agregado confere na publicação: o rascunho a recopia do catálogo ao
        // publicar, e depois de congelada ela não muda mais. O catálogo só responde pelo campo cuja origem é ele.
        private Result<ValoresDoCampo> ResolverOrigemDosValores(DadoColetado dado, DadoCandidatoView dadoNoCatalogo) =>
            OpcoesDoProcessoPorDado.OrigemDasOpcoes(dado) switch
            {
                OrigemValoresColeta.OpcoesDoProcesso => Result<ValoresDoCampo>.Success(OpcoesDoProcesso(dado)),
                OrigemValoresColeta.MunicipiosDoFada => Result<ValoresDoCampo>.Success(MunicipiosDoFada()),
                OrigemValoresColeta.MunicipiosDaProvaPresencial => Result<ValoresDoCampo>.Success(MunicipiosDaProvaPresencial()),
                OrigemValoresColeta.UnidadesFederativas => Result<ValoresDoCampo>.Success(UnidadesFederativas()),
                _ => DoCatalogo(dado, dadoNoCatalogo),
            };

        private ValoresDoCampo OpcoesDoProcesso(DadoColetado dado) =>
            [.. processo.OpcoesDoProcesso(dado.DadoCodigo).Select(static o => new ValorDominioDeclaradoCongelado(o.Codigo, o.Rotulo, o.Ordem))];

        private ValoresDoCampo MunicipiosDoFada() =>
            [.. VocabularioDeDados.MunicipiosDoFada(processo)
                .Select(static (m, ordem) => new ValorDominioDeclaradoCongelado(m.CodigoIbge, $"{m.Nome}/{m.Uf}", ordem))];

        private ValoresDoCampo MunicipiosDaProvaPresencial() =>
            [.. (processo.ProvaPresencial?.Municipios ?? [])
                .Select(static (m, ordem) => new ValorDominioDeclaradoCongelado(m.CodigoIbge, $"{m.Nome}/{m.Uf}", ordem))];

        private static ValoresDoCampo UnidadesFederativas() =>
            [.. ReferenciaCidadeGeo.UnidadesFederativas.Select(static (uf, ordem) => new ValorDominioDeclaradoCongelado(uf.Sigla, uf.Nome, ordem))];

        private Result<ValoresDoCampo> DoCatalogo(DadoColetado dado, DadoCandidatoView dadoNoCatalogo) =>
            dadoNoCatalogo.ValoresDominioDeclarados is { Count: > 0 }
                ? Declarados(dadoNoCatalogo)
                : Result<ValoresDoCampo>.Failure(SemTiposDeDeficiencia(dadoNoCatalogo) ?? SemOrigemDeValores(dado.DadoCodigo));

        // Ordenação canônica própria: o encoder não pode depender de o catálogo já vir ordenado, porque o catálogo valida
        // unicidade de Codigo, não de Ordem, e duas configurações equivalentes com empate produziriam bytes distintos sem o
        // desempate por código.
        private Result<ValoresDoCampo> Declarados(DadoCandidatoView dadoNoCatalogo)
        {
            ValoresDoCampo valores = [.. VocabularioDeDados.ValoresVigentes(dadoNoCatalogo, _valoresCitados)
                .OrderBy(static v => v.Ordem)
                .ThenBy(static v => v.Codigo, StringComparer.Ordinal)
                .Select(static v => new ValorDominioDeclaradoCongelado(v.Codigo, v.Descricao, v.Ordem, v.Orientacao))];

            return valores.Count == 0
                ? Result<ValoresDoCampo>.Failure(SemValoresVigentes(dadoNoCatalogo))
                : Result<ValoresDoCampo>.Success(valores);
        }

        /// <summary>
        /// O dado cujos valores são os tipos do cadastro de tipos de deficiência não tem o que oferecer
        /// quando o cadastro não tem tipo vivo: a recusa diz onde corrigir, e não cai na de fonte desconhecida.
        /// </summary>
        private static DomainError? SemTiposDeDeficiencia(DadoCandidatoView dadoNoCatalogo) =>
            dadoNoCatalogo.FonteValoresValor == FonteValoresDado.TiposDeDeficiencia
                ? new DomainError(
                    "ProcessoSeletivo.DadoColetadoSemValoresOfertados",
                    $"O dado coletado '{dadoNoCatalogo.Codigo}' oferece os tipos do cadastro de tipos de deficiência, e o cadastro não tem nenhum tipo ativo.")
                : null;

        // O dado do catálogo sem nenhum valor vigente não tem o que oferecer. A oferta vazia do processo e a do FADA
        // são da conferência da configuração, que a recusa uma vez só.
        private static DomainError SemValoresVigentes(DadoCandidatoView dadoNoCatalogo) =>
            SemTiposDeDeficiencia(dadoNoCatalogo)
            ?? new DomainError(
                "ProcessoSeletivo.DadoColetadoSemValoresOfertados",
                $"O dado coletado '{dadoNoCatalogo.Codigo}' é de seleção, mas resolveu zero valores selecionáveis.");

        private static DomainError SemOrigemDeValores(string dadoCodigo) =>
            new(
                "ProcessoSeletivo.DadoDeSelecaoSemOrigemDeValores",
                $"O dado coletado '{dadoCodigo}' está vinculado como seleção, mas o catálogo não declara valores de domínio para ele "
                + "e a fonte dos seus valores não é o processo nem o Fator de Atenuação das Desigualdades de Acesso (FADA) — não há de onde derivar os valores selecionáveis.");
    }
}
