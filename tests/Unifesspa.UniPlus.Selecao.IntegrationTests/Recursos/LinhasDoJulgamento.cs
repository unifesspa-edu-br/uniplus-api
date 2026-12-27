namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

/// <summary>
/// Monta o SQL que inclui uma linha nas tabelas do julgamento. As colunas se escrevem como <c>coluna=valor; coluna=valor</c>, e
/// um nome entre chaves no valor é trocado pelo identificador que o cenário deu a ele.
/// </summary>
internal static class LinhasDoJulgamento
{
    /// <summary>Bytes quaisquer: o banco não decifra o resultado.</summary>
    private const string Cifra = "resultado_cifrado=decode('01', 'hex'); resultado_hmac=decode('02', 'hex')";

    private const string DecisaoDaBanca = Cifra + "; justificativa_cifrada=decode('01', 'hex')";

    /// <summary>Por tabela, uma linha que o banco aceita depois de <see cref="JulgamentoDecididoESeguinte"/>.</summary>
    private static readonly Dictionary<string, string> Novas = new(StringComparer.Ordinal)
    {
        ["julgamentos_de_recurso"] = "id=gen_random_uuid(); processo_seletivo_id={processo}; inscricao_id={inscricao}; tipo_fase_origem_id={fase}; "
            + "etapa_processo_id=NULL; tipo_de_decisao='CLASSIFICACAO'; tipo_do_alvo=NULL; alvo=NULL; chamada_id=NULL; anterior_id={seguinte}; aberto_em=now()",
        ["recursos_do_julgamento"] = "id=gen_random_uuid(); julgamento_id={seguinte}; decisao_recorrida_id={outraDecisaoRecorrida}; "
            + "processo_seletivo_id={processo}; inscricao_id={inscricao}",
        ["encaminhamentos_do_recurso"] = "id=gen_random_uuid(); julgamento_id={julgamento}; processo_seletivo_id={processo}; banca_id={banca}; "
            + "versao_configuracao_id={versao}; numero=2; encaminhado_em=now(); indicado_por_emissor='emissor'; indicado_por_conta_id='conta'",
        ["propostas_do_julgamento"] = "id=gen_random_uuid(); julgamento_id={julgamento}; encaminhamento_id={encaminhamento}; numero=3; "
            + Cifra + "; registrada_por_conta='conta'; registrada_em=now()",
        ["votos_do_julgamento"] = "id=gen_random_uuid(); proposta_id={proposta}; lugar_id={designacao}; numero_no_lugar=2; designacao_de_quem_votou_id={designacao}; "
            + "funcao_do_voto='PRESIDENCIA'; deixou_o_lugar=false; "
            + Cifra + "; registrado_por_emissor='emissor'; registrado_por_conta_id='conta'; registrado_em=now()",
        ["votacoes_do_julgamento"] = "id=gen_random_uuid(); proposta_id={propostaDevolvida}; "
            + Cifra + "; ausentes=2; encerrada_em=now(); encerrada_por_emissor='emissor'; encerrada_por_conta_id='conta'",
        ["devolucoes_da_proposta"] = "id=gen_random_uuid(); proposta_id={proposta}; justificativa_cifrada=decode('01', 'hex'); "
            + "devolvida_por_emissor='emissor'; devolvida_por_conta_id='conta'; devolvida_em=now()",
        ["atribuicoes_do_julgamento"] = "id=gen_random_uuid(); julgamento_id={seguinte}; designacao_id={designacao}; atribuicao_anterior_id=NULL; "
            + "atribuida_por_emissor='emissor'; atribuida_por_conta_id='conta'; atribuida_em=now(); justificativa_cifrada=NULL; assumida_por_substituicao=false",
        ["decisoes_de_recurso"] = "id=gen_random_uuid(); julgamento_id={seguinte}; proposta_id={propostaDoSeguinte}; votacao_id={votacaoDoSeguinte}; " + DecisaoDaBanca
            + "; decidida_por_emissor='emissor'; decidida_por_conta_id='conta'; decidida_em=now()",
    };

    internal static IReadOnlyCollection<string> Tabelas => Novas.Keys;

    /// <summary>
    /// O julgamento com uma proposta devolvida e outra votada e decidida, atribuído a uma pessoa e depois passado a outra, e o
    /// julgamento seguinte, com uma proposta de votação encerrada, ainda sem decisão e sem atribuição.
    /// </summary>
    internal static string JulgamentoDecididoESeguinte(IReadOnlyDictionary<string, Guid> identificadores) => string.Concat(new[]
    {
        ("julgamentos_de_recurso", "id={julgamento}; anterior_id=NULL"),
        ("recursos_do_julgamento", "julgamento_id={julgamento}; decisao_recorrida_id={decisaoRecorrida}"),
        ("encaminhamentos_do_recurso", "id={encaminhamento}; numero=1"),
        ("propostas_do_julgamento", "id={propostaDevolvida}; numero=1"),
        ("devolucoes_da_proposta", "proposta_id={propostaDevolvida}"),
        ("propostas_do_julgamento", "id={proposta}; numero=2"),
        ("votos_do_julgamento", "numero_no_lugar=1"),
        ("votacoes_do_julgamento", "id={votacao}; proposta_id={proposta}"),
        ("decisoes_de_recurso", "julgamento_id={julgamento}; proposta_id={proposta}; votacao_id={votacao}"),
        ("atribuicoes_do_julgamento", "id={atribuicao}; julgamento_id={julgamento}"),
        ("atribuicoes_do_julgamento",
            "id={sucessora}; julgamento_id={julgamento}; atribuicao_anterior_id={atribuicao}; justificativa_cifrada=decode('01', 'hex')"),
        ("julgamentos_de_recurso", "id={seguinte}; anterior_id={julgamento}"),
        ("encaminhamentos_do_recurso", "id={encaminhamentoDoSeguinte}; julgamento_id={seguinte}; numero=1"),
        ("propostas_do_julgamento", "id={propostaDoSeguinte}; julgamento_id={seguinte}; encaminhamento_id={encaminhamentoDoSeguinte}; numero=1"),
        ("votacoes_do_julgamento", "id={votacaoDoSeguinte}; proposta_id={propostaDoSeguinte}"),
    }.Select(linha => Inserir(linha.Item1, identificadores, linha.Item2)));

    /// <summary>A linha nova da tabela, com as colunas de <paramref name="alteracoes"/> no lugar das originais.</summary>
    internal static string Inserir(string tabela, IReadOnlyDictionary<string, Guid> identificadores, string alteracoes = "")
    {
        Dictionary<string, string> colunas = Colunas(Novas[tabela]);
        foreach ((string coluna, string valor) in Colunas(alteracoes)) { colunas[coluna] = valor; }
        string sql = $"INSERT INTO selecao.{tabela} ({string.Join(", ", colunas.Keys)}) VALUES ({string.Join(", ", colunas.Values)});\n";
        return identificadores.Aggregate(sql, (texto, identificador) =>
            texto.Replace($"{{{identificador.Key}}}", $"'{identificador.Value}'", StringComparison.Ordinal));
    }

    private static Dictionary<string, string> Colunas(string texto) => texto
        .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(static coluna => coluna.Split('=', 2))
        .ToDictionary(static partes => partes[0], static partes => partes[1], StringComparer.Ordinal);
}
