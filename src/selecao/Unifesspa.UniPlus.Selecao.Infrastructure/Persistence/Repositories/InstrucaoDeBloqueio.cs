namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>
/// O bloqueio que o banco aplica, de uma linha ou de um assunto do processo, escolhido entre os que o módulo conhece. O texto é
/// fixo e o identificador entra sempre como parâmetro, na posição <c>{1}</c>: nada que chega de fora compõe o comando.
/// </summary>
internal sealed class InstrucaoDeBloqueio
{
    private InstrucaoDeBloqueio(string comando) => Comando = comando;

    /// <summary>A linha do processo, exclusiva: quem muta o processo, inclusive publicação.</summary>
    public static InstrucaoDeBloqueio ProcessoExclusivo { get; } =
        new("SELECT 1 FROM selecao.processos_seletivos WHERE id = {1} FOR UPDATE");

    /// <summary>Não impede a inserção de linha com chave estrangeira para o processo.</summary>
    public static InstrucaoDeBloqueio ProcessoExclusivoQueAceitaLinhasFilhas { get; } =
        new("SELECT 1 FROM selecao.processos_seletivos WHERE id = {1} FOR NO KEY UPDATE");

    /// <summary>A linha do processo, compartilhada: quem decide sobre o processo sem mudá-lo (inscrição). Convive com outra compartilhada e espera a exclusiva.</summary>
    public static InstrucaoDeBloqueio ProcessoCompartilhado { get; } =
        new("SELECT 1 FROM selecao.processos_seletivos WHERE id = {1} FOR SHARE");

    /// <summary>
    /// O cálculo da classificação do processo, exclusivo: quem calcula. Não é de linha: quem só toma a do processo não a espera.
    /// O bloqueio termina ao fim da transação.
    /// </summary>
    public static InstrucaoDeBloqueio CalculoDaClassificacaoExclusivo { get; } =
        new("SELECT pg_advisory_xact_lock(hashtextextended('selecao.calculo_da_classificacao:' || {1}::text, 0))");

    /// <summary>
    /// O cálculo da classificação do processo, compartilhado: quem muda a inscrição que o cálculo lê. Convive com outro
    /// compartilhado e espera quem calcula.
    /// </summary>
    public static InstrucaoDeBloqueio CalculoDaClassificacaoCompartilhado { get; } =
        new("SELECT pg_advisory_xact_lock_shared(hashtextextended('selecao.calculo_da_classificacao:' || {1}::text, 0))");

    /// <summary>A linha da inscrição, exclusiva entre os pedidos do mesmo recurso. Não impede a inserção de linha com chave estrangeira para a inscrição.</summary>
    public static InstrucaoDeBloqueio InscricaoExclusivaQueAceitaLinhasFilhas { get; } =
        new("SELECT 1 FROM selecao.inscricoes WHERE id = {1} FOR NO KEY UPDATE");

    /// <summary>As linhas das portarias, na ordem do identificador: quem confirma uma composição que passa por elas.</summary>
    public static InstrucaoDeBloqueio PortariasCompartilhadas { get; } =
        new("SELECT 1 FROM selecao.portarias_de_designacao WHERE id = ANY({1}) AND processo_seletivo_id = {2} ORDER BY id FOR SHARE");

    /// <summary>A linha da portaria, exclusiva: quem muda a portaria ou as pessoas dela.</summary>
    public static InstrucaoDeBloqueio PortariaExclusiva { get; } =
        new("SELECT 1 FROM selecao.portarias_de_designacao WHERE id = {1} AND processo_seletivo_id = {2} FOR UPDATE");

    /// <summary>A linha da portaria em que a pessoa consta, compartilhada: quem escolhe a pessoa para uma banca.</summary>
    public static InstrucaoDeBloqueio PortariaDaPessoaCompartilhada { get; } =
        new("SELECT 1 FROM selecao.portarias_de_designacao WHERE id = (SELECT portaria_id FROM selecao.pessoas_da_portaria WHERE id = {1}) AND processo_seletivo_id = {2} FOR SHARE");

    /// <summary>A numeração das portarias do processo, que não é de linha: o número conferido como livre ainda não está gravado.</summary>
    public static InstrucaoDeBloqueio NumeracaoDasPortarias { get; } =
        new("SELECT pg_advisory_xact_lock(hashtextextended('selecao.numero_da_portaria:' || {1}::text, 0))");

    /// <summary>A linha da banca, compartilhada: quem altera sua composição em montagem.</summary>
    public static InstrucaoDeBloqueio BancaCompartilhada { get; } =
        new("SELECT 1 FROM selecao.bancas WHERE id = {1} AND processo_seletivo_id = {2} FOR SHARE");

    /// <summary>Não impede a inserção de linha com chave estrangeira para a banca.</summary>
    public static InstrucaoDeBloqueio BancaExclusivaQueAceitaLinhasFilhas { get; } =
        new("SELECT 1 FROM selecao.bancas WHERE id = {1} AND processo_seletivo_id = {2} FOR NO KEY UPDATE");

    /// <summary>As linhas das bancas, na ordem do identificador, sem impedir a inserção de linha com chave estrangeira para elas.</summary>
    public static InstrucaoDeBloqueio BancasExclusivasQueAceitamLinhasFilhas { get; } =
        new("SELECT 1 FROM selecao.bancas WHERE id = ANY({1}) AND processo_seletivo_id = {2} ORDER BY id FOR NO KEY UPDATE");

    /// <summary>A linha da banca, exclusiva: quem retira sua declaração.</summary>
    public static InstrucaoDeBloqueio BancaExclusiva { get; } =
        new("SELECT 1 FROM selecao.bancas WHERE id = {1} FOR UPDATE");

    /// <summary>As designações de uma pessoa na banca, sem impedir a inserção de linha com chave estrangeira para elas.</summary>
    public static InstrucaoDeBloqueio DesignacoesDaPessoaNaBanca { get; } =
        new("SELECT 1 FROM selecao.designacoes_na_banca WHERE banca_id = {1} AND pessoa_emissor = {2} AND pessoa_conta_id = {3} ORDER BY id FOR NO KEY UPDATE");

    /// <summary>Uma designação, se for da banca, sem impedir a inserção de linha com chave estrangeira para ela.</summary>
    public static InstrucaoDeBloqueio DesignacaoDaBanca { get; } =
        new("SELECT 1 FROM selecao.designacoes_na_banca WHERE id = {1} AND banca_id = {2} FOR NO KEY UPDATE");

    /// <summary>
    /// As linhas das avaliações que forem da banca, na ordem do identificador, sem impedir a inserção de linha com chave estrangeira
    /// para elas.
    /// </summary>
    public static InstrucaoDeBloqueio AvaliacoesDaBanca { get; } =
        new("SELECT 1 FROM selecao.avaliacoes_da_convocacao avaliacao JOIN selecao.encaminhamentos_da_convocacao encaminhamento " +
            "ON encaminhamento.id = avaliacao.encaminhamento_id WHERE avaliacao.id = ANY({1}) AND encaminhamento.banca_id = {2} ORDER BY avaliacao.id FOR NO KEY UPDATE OF avaliacao");

    /// <summary>As avaliações da inscrição, na ordem do identificador: o reenvio de documentos e a atribuição ou a decisão sobre eles acontecem um depois do outro.</summary>
    public static InstrucaoDeBloqueio AvaliacoesDaInscricaoCompartilhadas { get; } =
        new("SELECT 1 FROM selecao.avaliacoes_da_convocacao avaliacao JOIN selecao.encaminhamentos_da_convocacao encaminhamento " +
            "ON encaminhamento.id = avaliacao.encaminhamento_id WHERE encaminhamento.inscricao_id = {1} ORDER BY avaliacao.id FOR SHARE OF avaliacao");

    /// <summary>
    /// As linhas das sessões que forem da banca, na ordem do identificador, sem impedir a inserção de linha com chave estrangeira para
    /// elas.
    /// </summary>
    public static InstrucaoDeBloqueio SessoesDaBanca { get; } =
        new("SELECT 1 FROM selecao.sessoes_da_banca WHERE id = ANY({1}) AND banca_id = {2} ORDER BY id FOR NO KEY UPDATE");

    /// <summary>A linha do rascunho, exclusiva: quem substitui, exclui ou publica o rascunho.</summary>
    public static InstrucaoDeBloqueio RascunhoExclusivo { get; } =
        new("SELECT 1 FROM selecao.rascunhos_processos_seletivos WHERE id = {1} FOR UPDATE");

    /// <summary>A linha do rascunho, compartilhada: convive com outra compartilhada e espera a exclusiva.</summary>
    public static InstrucaoDeBloqueio RascunhoCompartilhado { get; } =
        new("SELECT 1 FROM selecao.rascunhos_processos_seletivos WHERE id = {1} FOR SHARE");

    public string Comando { get; }
}
