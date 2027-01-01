namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Um grupo repetível do formulário congelado, com os dados dos campos dele e se o próprio candidato é um dos membros.</summary>
internal sealed record GrupoDoProcesso(
    string Codigo, string Rotulo, string? Secao, int Ordem, IReadOnlyDictionary<string, DadoDoProcesso> Subitens, bool IncluiCandidato);

/// <summary>Um campo identificador do formulário congelado: o dado e o grupo repetível que o abriga, quando há.</summary>
internal sealed record CampoIdentificador(string DadoCodigo, string? GrupoCodigo, bool EhCpf);

/// <summary>
/// Os dados da inscrição como a versão do processo os congelou: os coletados (fora e dentro de grupo) e os derivados,
/// e o título que cada seção do formulário de inscrição tem na versão.
/// Lê só o envelope congelado, nunca o catálogo vivo (a Seleção congela por cópia na publicação).
/// </summary>
internal sealed record DadosDaVersao(
    IReadOnlyDictionary<string, DadoDoProcesso> Coletados,
    IReadOnlyList<GrupoDoProcesso> Grupos,
    IReadOnlyDictionary<string, DadoDoProcesso> Derivados,
    IReadOnlyDictionary<string, string> TitulosDasSecoes)
{
    /// <summary>Extrai os dados dos formulários que a inscrição responde do envelope reidratado.</summary>
    public static DadosDaVersao De(EnvelopeReidratado envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);

        return DosFormularios(envelope, FormulariosDaInscricaoNaVersao.De(envelope.Configuracao));
    }

    /// <summary>Extrai da versão lida os dados dos formulários informados, como os de uma convocação.</summary>
    public static DadosDaVersao DosFormularios(EnvelopeReidratado envelope, IReadOnlyList<FormularioProcesso> formularios)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(formularios);

        Dictionary<string, Dictionary<string, string>> declaradas = OpcoesDeclaradasPorDado(envelope);
        Dictionary<string, DadoDoProcesso> derivados = envelope.DadosDeCatalogo.DadosDerivadosCongelados!.ToDictionary(
            static d => d.Key, d => Derivado(d.Value, envelope), StringComparer.Ordinal);

        return new DadosDaVersao(
            ColetadosForaDeGrupo(envelope, formularios, declaradas), GruposDaInscricao(envelope, formularios, declaradas), derivados, TitulosDasPaginas(formularios));
    }

    private static Dictionary<string, Dictionary<string, string>> OpcoesDeclaradasPorDado(EnvelopeReidratado envelope)
    {
        Dictionary<string, Dictionary<string, string>> doProcesso = [];
        foreach (OpcaoDoDado opcao in envelope.Configuracao.Coleta.OpcoesDeclaradas)
        {
            if (!doProcesso.TryGetValue(opcao.DadoCodigo, out Dictionary<string, string>? porCodigo))
            {
                doProcesso[opcao.DadoCodigo] = porCodigo = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            porCodigo[opcao.Codigo] = opcao.Rotulo;
        }

        return doProcesso;
    }

    private static DadoDoProcesso Coletado(
        DadoColetado dado, Dictionary<string, Dictionary<string, string>> declaradas, EnvelopeReidratado envelope) => new(
        dado.DadoCodigo,
        dado.Rotulo,
        dado.Descricao,
        FormasDoValorDoItem.De(dado.TipoDeCampo),
        dado.ComponenteExibicao is { } codigo ? CatalogoDe<ComponenteDeExibicao>.Obter(codigo) : null,
        Classificacao(dado.ClassificacaoProtecao),
        string.IsNullOrWhiteSpace(dado.HipoteseLegal) ? null : dado.HipoteseLegal,
        dado.PaginaCodigo,
        dado.Ordem,
        dado.OrigemValores == OrigemValoresColeta.UnidadesFederativas ? NomesDasUfs() : Opcoes(dado.DadoCodigo, declaradas, envelope),
        ConjuntoBasicoDaInscricao.EhCpf(dado.DadoCodigo, dado.Formato));

    private static Dictionary<string, DadoDoProcesso> ColetadosForaDeGrupo(
        EnvelopeReidratado envelope, IReadOnlyList<FormularioProcesso> formularios, Dictionary<string, Dictionary<string, string>> declaradas) =>
        envelope.Configuracao.Coleta.Itens
            .Where(f => formularios.Any(formulario => formulario.Id == f.FormularioId))
            .GroupBy(static f => f.DadoCodigo, StringComparer.Ordinal)
            .ToDictionary(static g => g.Key, g => Coletado(g.First(), declaradas, envelope), StringComparer.Ordinal);

    private static List<GrupoDoProcesso> GruposDaInscricao(
        EnvelopeReidratado envelope, IReadOnlyList<FormularioProcesso> formularios, Dictionary<string, Dictionary<string, string>> declaradas) =>
    [
        .. envelope.Configuracao.Coleta.GruposColetados
            .Where(g => formularios.Any(formulario => formulario.Id == g.FormularioId))
            .Select(g => new GrupoDoProcesso(
                g.Codigo, g.Rotulo, g.PaginaCodigo, g.Ordem,
                g.Subitens.GroupBy(static s => s.DadoCodigo, StringComparer.Ordinal)
                    .ToDictionary(static s => s.Key, s => Coletado(s.First(), declaradas, envelope), StringComparer.Ordinal),
                g.IncluiCandidato)),
    ];

    // O código da seção só é único dentro do formulário: o título da seção de mesmo código vem do primeiro formulário, em ordem de código.
    private static Dictionary<string, string> TitulosDasPaginas(IReadOnlyList<FormularioProcesso> formularios) =>
        formularios
            .SelectMany(static f => f.Paginas)
            .GroupBy(static pagina => pagina.Codigo, StringComparer.Ordinal)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.First().Titulo, StringComparer.Ordinal);

    /// <summary>
    /// Os campos identificadores de código <paramref name="dadoCodigo"/>: com <paramref name="emGrupo"/>, um por grupo
    /// repetível que o contém; sem ele, só o de fora de grupo. Quem pede a ocorrência de um grupo nunca recebe o campo da
    /// raiz, e quem não a pede nunca recebe o de grupo. Vazio quando o dado não existe na versão ou não é classificado como
    /// identificador. Só o campo assim
    /// classificado se revela, e a resposta que o guarda é a cifrada com a chave dos identificadores: o handler não decide de
    /// onde o valor vem. O mesmo dado pode estar em mais de um grupo; quem localiza a ocorrência escolhe o grupo.
    /// </summary>
    public IReadOnlyList<CampoIdentificador> Identificadores(string dadoCodigo, bool emGrupo)
    {
        if (!emGrupo)
        {
            return Coletados.TryGetValue(dadoCodigo, out DadoDoProcesso? fora) && fora.Classificacao == ClassificacaoDeProtecao.Identificador
                ? [new CampoIdentificador(dadoCodigo, null, fora.EhCpf)]
                : [];
        }

        return
        [
            .. Grupos
                .Where(g => g.Subitens.TryGetValue(dadoCodigo, out DadoDoProcesso? membro) && membro.Classificacao == ClassificacaoDeProtecao.Identificador)
                .Select(g => new CampoIdentificador(dadoCodigo, g.Codigo, g.Subitens[dadoCodigo].EhCpf)),
        ];
    }

    /// <summary>
    /// A classificação mais alta que a versão congelou para o nome exibido (nome civil e nome social). A classificação que
    /// não se resolve, ou a versão que não coleta nome algum, vale como sensível: na dúvida, a permissão mais restrita.
    /// </summary>
    public ClassificacaoDeProtecao ClassificacaoDoNome()
    {
        ClassificacaoDeProtecao[] congeladas =
        [
            .. PreferenciaDoNome.CodigosDosNomes
                .Where(Coletados.ContainsKey)
                .Select(codigo => Coletados[codigo].Classificacao)
                .Select(static classificacao => ClassificacoesDeProtecao.Resolvida(classificacao)),
        ];

        return congeladas.Length == 0 ? ClassificacaoDeProtecao.Sensivel : congeladas.Max();
    }

    /// <summary>
    /// A base legal que a versão congelou para os campos de nome que coleta, as distintas separadas por ponto e vírgula.
    /// Nula quando algum campo de nome não a tem, ou quando a versão não coleta nome algum: na dúvida, o nome sensível não
    /// sai.
    /// </summary>
    public string? BaseLegalDoNome()
    {
        DadoDoProcesso[] nomes =
        [
            .. PreferenciaDoNome.CodigosDosNomes
                .Where(Coletados.ContainsKey)
                .Select(codigo => Coletados[codigo]),
        ];

        return nomes.Length > 0 && nomes.All(static n => !string.IsNullOrWhiteSpace(n.BaseLegal))
            ? string.Join("; ", nomes.Select(static n => n.BaseLegal).Distinct(StringComparer.Ordinal))
            : null;
    }

    private static DadoDoProcesso Derivado(DadoDerivadoCongelado derivado, EnvelopeReidratado envelope) =>
        new(
            derivado.Codigo,
            derivado.Nome,
            derivado.Descricao,
            FormasDoValorDoItem.De(derivado.Dominio, derivado.Cardinalidade),
            derivado.ComponenteExibicao is { } codigo ? CatalogoDe<ComponenteDeExibicao>.Obter(codigo) : null,
            Classificacao(derivado.ClassificacaoProtecao),
            string.IsNullOrWhiteSpace(derivado.HipoteseLegal) ? null : derivado.HipoteseLegal,
            Secao: null,
            Ordem: null,
            OpcoesDoDerivado(derivado.Codigo, envelope),
            EhCpf: false);

    /// <summary>A UF de residência sai pelo nome, como a UF coletada; os demais derivados, pelo vocabulário que a versão congelou.</summary>
    private static Dictionary<string, string> OpcoesDoDerivado(string codigo, EnvelopeReidratado envelope) =>
        string.Equals(codigo, DerivadosDoSistemaInscricao.UfDeResidencia, StringComparison.Ordinal)
            ? NomesDasUfs()
            : DescricoesDoDominio(codigo, envelope);

    /// <summary>
    /// O rótulo de cada UF, pela lista fixa do Kernel e não pelo que a versão congelou: a UF sai sempre pelo nome, venha o
    /// valor como sigla ou como código IBGE.
    /// </summary>
    private static Dictionary<string, string> NomesDasUfs()
    {
        Dictionary<string, string> nomes = new(StringComparer.Ordinal);
        foreach (UnidadeFederativa uf in UnidadesFederativas.Todas)
        {
            nomes[uf.Sigla] = uf.Nome;
            nomes[uf.CodigoIbge] = uf.Nome;
        }

        return nomes;
    }

    private static Dictionary<string, string> Opcoes(
        string dadoCodigo, Dictionary<string, Dictionary<string, string>> doProcesso, EnvelopeReidratado envelope)
    {
        Dictionary<string, string> opcoes = new(DescricoesDoDominio(dadoCodigo, envelope), StringComparer.Ordinal);
        if (doProcesso.TryGetValue(dadoCodigo, out Dictionary<string, string>? declaradas))
        {
            foreach ((string codigo, string rotulo) in declaradas)
            {
                opcoes[codigo] = rotulo;
            }
        }

        return opcoes;
    }

    private static Dictionary<string, string> DescricoesDoDominio(string dadoCodigo, EnvelopeReidratado envelope)
    {
        Dictionary<string, string> descricoes = new(StringComparer.Ordinal);
        if (envelope.DadosDeCatalogo.ValoresSelecionaveisCongelados?.GetValueOrDefault(dadoCodigo) is { } valores)
        {
            foreach (ValorDominioDeclaradoCongelado valor in valores)
            {
                descricoes[valor.Codigo] = valor.Descricao ?? valor.Codigo;
            }
        }

        ComplementarDescricoes(dadoCodigo, envelope, descricoes);
        return descricoes;
    }

    private static void ComplementarDescricoes(string dadoCodigo, EnvelopeReidratado envelope, Dictionary<string, string> descricoes)
    {
        if (envelope.DadosDeCatalogo.MetadadosDadosCongelados?.GetValueOrDefault(dadoCodigo)?.ValoresDominioDeclarados is { } declarados)
        {
            foreach (ValorDominioDeclaradoCongelado valor in declarados)
            {
                descricoes.TryAdd(valor.Codigo, valor.Descricao ?? valor.Codigo);
            }
        }
    }

    private static ClassificacaoDeProtecao Classificacao(string? token) =>
        ClassificacoesDeProtecao.Resolvida(ClassificacoesDeProtecao.TryAnalisar(token, out ClassificacaoDeProtecao classificacao) ? classificacao : null);
}
