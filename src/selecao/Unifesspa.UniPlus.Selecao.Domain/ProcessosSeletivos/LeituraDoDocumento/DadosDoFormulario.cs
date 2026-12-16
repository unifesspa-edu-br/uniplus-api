namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>
/// O que o formulário declara de si, lido do documento: o código, a fase pela chave, se é obrigatório e o título, com as recusas na ordem
/// código, fase, obrigatoriedade, título e repetição, e a estrutura das páginas. A fase que a leitura recusou deixa o formulário sem
/// fase para julgar e sem causa nova.
/// </summary>
internal sealed record DadosDoFormulario(
    FormularioDeclarado? Declarado, bool FaseCortada, IReadOnlyList<FieldError> Recusas, IReadOnlyList<FieldError> RecusasDaEstrutura)
{
    private const string CampoDaFase = "faseChave";

    // Só carrega a obrigatoriedade quando o código foi recusado: a declaração com ele nunca é usada.
    private static readonly CodigoDoFormulario CodigoProvisorio = CodigoDoFormulario.Criar("PROVISORIO").Value!;

    private static readonly DomainError FaseForaDoCronograma = new(
        FormularioProcessoErrorCodes.FaseForaDoCronograma, "A fase do formulário não está no cronograma do processo.");

    internal static DadosDoFormulario Ler(FormularioNoDocumento formulario, ContextoDaLeituraDaColeta contexto, PaginaLida[] paginas)
    {
        Result<CodigoDoFormulario> codigo = CodigoDoFormulario.Criar(formulario.Codigo);
        ParteCitadaNoDocumento fase = formulario.FaseChave is { } chave ? ParteCitadaNoDocumento.De(chave, contexto.Fases) : default;
        FieldError[] daFase = fase.Inexistente && formulario.FaseChave is not null ? [new(CampoDaFase, FaseForaDoCronograma)] : [];
        (FormularioDeclarado declaradoComCodigo, List<FieldError> daObrigatoriedade) =
            FormularioDeclarado.Declarar(codigo.Value ?? CodigoProvisorio, fase.Id, formulario.Obrigatorio);
        FormularioDeclarado? declarado = codigo.IsSuccess ? declaradoComCodigo : null;
        FieldError[] recusas =
        [
            .. codigo.Errors.Select(static recusa => recusa.NoCaminhoDoItem("codigo")),
            .. daFase.Concat(daObrigatoriedade).Concat(FormaDoCabecalho.ValidarTitulo(formulario.Titulo)),
            .. new[] { contexto.Repeticoes.Da($"formularios[{formulario.PosicaoNoDocumento}]") }.OfType<FieldError>(),
        ];

        return new(declarado, fase.RecusadaNaLeitura, recusas, EstruturaDasPaginas(formulario, contexto.Cronograma, declarado, fase, paginas));
    }

    /// <summary>As recusas do formulário, as das páginas e as da estrutura delas, no campo relativo ao formulário.</summary>
    internal IReadOnlyList<FieldError> RecusasComAsPaginas(PaginaLida[] paginas) =>
        [.. Recusas, .. paginas.SelectMany(static pagina => pagina.Recusas), .. RecusasDaEstrutura];

    /// <summary>O formulário, quando nada dele foi recusado nem cortado; a fábrica só é chamada com tudo conferido.</summary>
    internal FormularioProcesso? Criar(FormularioNoDocumento formulario, CronogramaDoProcesso cronograma, PaginaLida[] paginas)
    {
        if (Declarado is null || FaseCortada || Recusas.Count > 0 || RecusasDaEstrutura.Count > 0 || paginas.Any(static pagina => pagina.Pagina is null || pagina.Recusas.Count > 0))
        {
            return null;
        }

        Result<FormularioProcesso> criado = FormularioProcesso.Criar(Declarado, cronograma, formulario.Titulo, [.. paginas.Select(static pagina => pagina.Pagina!)]);
        return criado.Value is { } formularioCriado ? ComAsDeclaracoesDoDocumento(formularioCriado, formulario) : null;
    }

    private static FormularioProcesso ComAsDeclaracoesDoDocumento(FormularioProcesso formularioCriado, FormularioNoDocumento formulario)
    {
        formularioCriado.DeclararConsequenciaDaFaltaDeEnvio(formulario.ConsequenciaDaFaltaDeEnvio);
        formularioCriado.DeclararPrazoDeEnvio(formulario.PrazoDeEnvio);
        formularioCriado.DeclararEtapaProdutora(formulario.EtapaProdutoraChave);
        formularioCriado.DeclararEnvioComOCadastroEmAnalise(formulario.PermiteEnviarComOCadastroEmAnalise);
        return formularioCriado;
    }

    // As páginas recusadas ainda podem declarar o tipo e o bloco necessários à conferência do conjunto.
    private static IReadOnlyList<FieldError> EstruturaDasPaginas(
        FormularioNoDocumento formulario, CronogramaDoProcesso cronograma, FormularioDeclarado? declarado, ParteCitadaNoDocumento fase, PaginaLida[] paginas)
    {
        bool serveAInscricao = declarado is null || fase.RecusadaNaLeitura || declarado.Estrutura(cronograma).ServeAFaseDeInscricao;
        DeclaracaoDoFormulario declaracao = new(serveAInscricao, formulario.Obrigatorio ?? false);
        PaginaLidaNaEstrutura[] estruturas = [.. paginas.Select(static pagina => pagina.Reconhecida)];

        return EstruturaFormulario.ValidarPaginasLidas(declaracao, estruturas);
    }
}
