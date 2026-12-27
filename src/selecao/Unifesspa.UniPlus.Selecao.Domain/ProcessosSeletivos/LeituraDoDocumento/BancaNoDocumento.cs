namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma banca que a fase requer, com a posição dela na lista enviada. O tipo, obrigatório no esquema, e as categorias dos candidatos atendidos vão pelo código de catálogo
/// como foi escrito; a regra de deliberação ausente é nula. As modalidades da convocação ausentes são nulas; a lista declarada vazia é recusada. Os itens de conferência ausentes são nulos.
/// </summary>
public sealed record BancaNoDocumento(
    int PosicaoNoDocumento,
    string Chave,
    string TipoBancaCodigo,
    IReadOnlyList<string> CategoriasDocumentoCodigos,
    DeclaracaoDaDeliberacao? RegraDeDeliberacao,
    string? ConsequenciaDaAusencia = null,
    decimal? LimiteDeCadastrosPorAvaliador = null,
    string? FormaDeAtribuicaoAosAvaliadores = null,
    IReadOnlyList<string>? ModalidadesDaConvocacao = null,
    IReadOnlyList<ItemDeConferenciaDeclarado>? ItensDeConferencia = null,
    SessaoDeclarada? FormaDaSessao = null,
    LiberacaoDeclarada? LiberacaoDaDeclaracao = null,
    bool? ImpedeQuemAvaliouDeJulgarORecurso = null,
    string? CriterioDeAtribuicaoDoRecurso = null,
    bool? PresidenciaPodeRedesignarAnalise = null,
    bool? PresidenciaPodeRedesignarRecurso = null,
    string? BancaQueJulgaORecurso = null);
