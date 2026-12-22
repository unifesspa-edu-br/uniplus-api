namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê uma exigência pelas fábricas do domínio e acumula todas as recusas independentes, na ordem em que orientam: a chave, as citações
/// (fase, etapa e tipo de documento), o formulário, a forma da exigência, as condições, as bases legais e os requisitos. A fábrica só é
/// chamada quando nada foi recusado nem cortado, porque ela exige a fase e o tipo já resolvidos. Os dados que o documento comprova são os que
/// o autor declarou, e a conferência de o processo os coletar é anterior ao congelamento.
/// </summary>
internal static class LeituraDeUmDocumentoExigido
{
    private const string CampoDoFormulario = "formularioCodigo";
    private const string CampoDaExigenciaDeEnvio = "exigenciaDeEnvioChave";

    internal static ExigenciaLida Ler(ExigenciaNoDocumento exigencia, CadastrosCitadosNoDocumento cadastros, FasesLidas fases, EtapasLidas etapas, Guid? idPublicado)
    {
        Result<ChaveLocal> chave = ChaveLocal.Criar(exigencia.Chave);
        CitacoesDaExigencia citacoes = LeituraDasCitacoesDaExigencia.Ler(exigencia, cadastros, fases, etapas);
        PartesDaExigencia partes = ComExigenciaDeEnvio(LerPartes(exigencia, citacoes.Tipo?.PadraoDeArquivo, fases), exigencia.ExigenciaDeEnvioChave);
        FieldError[] recusas = [.. chave.Errors.Select(static recusa => recusa.NoCaminhoDoItem("chave")), .. citacoes.Recusas, .. partes.Recusas];

        return recusas.Length == 0 && citacoes.Completas && partes.Completas
            ? Criar(exigencia, chave.Value, citacoes, partes, idPublicado)
            : new(null, exigencia.PosicaoNoDocumento, exigencia.Chave, recusas);
    }

    private static PartesDaExigencia LerPartes(ExigenciaNoDocumento exigencia, PadraoDeArquivoDoTipo? padrao, FasesLidas fases)
    {
        Result<CodigoDoFormulario> formulario = CodigoDoFormulario.Criar(exigencia.FormularioCodigo);
        ParteLida<IReadOnlyList<CondicaoGatilho>> condicoes = LeituraDasCondicoesDaExigencia.Ler(exigencia.Condicoes);
        ParteLida<IReadOnlyList<DocumentoExigidoBaseLegal>> bases = LeituraDasBasesLegais.DoDocumento(exigencia.BasesLegais);
        ParteLida<RequisitosDoDocumento> requisitos = LeituraDosRequisitosDaExigencia.Ler(exigencia, padrao, fases);
        FieldError[] recusas =
        [
            .. formulario.Errors.Select(static recusa => recusa.NoCaminhoDoItem(CampoDoFormulario)),
            .. FormaDaExigencia(exigencia),
            .. condicoes.Recusas,
            .. bases.Recusas,
            .. requisitos.Recusas,
        ];

        return new(formulario.Value, condicoes.Valor, bases.Valor, requisitos.Valor, !requisitos.Cortada, recusas);
    }

    private static PartesDaExigencia ComExigenciaDeEnvio(PartesDaExigencia partes, string? indicada)
    {
        if (indicada is null)
        {
            return partes;
        }

        Result<ChaveLocal> chave = ChaveLocal.Criar(indicada);
        return partes with
        {
            ExigenciaDeEnvioChave = chave.IsSuccess ? chave.Value : null,
            Recusas = [.. partes.Recusas, .. chave.Errors.Select(static recusa => recusa.NoCaminhoDoItem(CampoDaExigenciaDeEnvio))],
        };
    }

    private static ExigenciaLida Criar(ExigenciaNoDocumento exigencia, ChaveLocal chave, CitacoesDaExigencia citacoes, PartesDaExigencia partes, Guid? idPublicado)
    {
        DocumentoExigidoDeclarado declarado = new(
            citacoes.Tipo!,
            new MomentoDaExigencia(citacoes.FaseId!.Value, citacoes.EtapaId, partes.Formulario!),
            new AplicabilidadeDaExigencia(exigencia.Aplicabilidade, partes.Condicoes!),
            new IndeferimentoDoDocumento(exigencia.Obrigatorio, CodigoDoValorLido.De(exigencia.ConsequenciaDoDescumprimento), partes.BasesLegais!),
            partes.Requisitos!,
            exigencia.DadosComprovados,
            partes.ExigenciaDeEnvioChave);
        Result<DocumentoExigido> criado = DocumentoExigido.Criar(chave, declarado);

        return new(criado.IsSuccess && idPublicado is { } id ? DocumentoExigido.Reidratar(chave, id, declarado) : criado.Value,
            exigencia.PosicaoNoDocumento, exigencia.Chave, criado.Errors);
    }

    // A forma da exigência que a fábrica confere: a aplicabilidade, a consequência, os dados comprovados, a obrigatoriedade e o tamanho máximo.
    private static IEnumerable<FieldError> FormaDaExigencia(ExigenciaNoDocumento exigencia) =>
    [
        .. DocumentoExigido.ValidarFormaBasica(
            exigencia.Aplicabilidade,
            CodigoDoValorLido.De(exigencia.ConsequenciaDoDescumprimento),
            exigencia.Condicoes is { Count: 0 } ? null : exigencia.Condicoes?.Sum(static alternativa => alternativa.Count) ?? 0,
            exigencia.DadosComprovados,
            exigencia.Obrigatorio),
        .. RequisitosDoDocumento.ValidarTamanho(exigencia.TamanhoDeclarado()),
    ];
}

/// <summary>O formulário, as condições, as bases legais e os requisitos da exigência, nulos quando recusados, e as recusas na ordem em que orientam.</summary>
internal sealed record PartesDaExigencia(
    CodigoDoFormulario? Formulario,
    IReadOnlyList<CondicaoGatilho>? Condicoes,
    IReadOnlyList<DocumentoExigidoBaseLegal>? BasesLegais,
    RequisitosDoDocumento? Requisitos,
    bool SemCorte,
    IReadOnlyList<FieldError> Recusas)
{
    internal ChaveLocal? ExigenciaDeEnvioChave { get; init; }

    internal bool Completas => SemCorte && Formulario is not null && Condicoes is not null && BasesLegais is not null && Requisitos is not null;
}
