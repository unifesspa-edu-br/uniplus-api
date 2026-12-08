namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As cópias que a distribuição de vagas, o atendimento, o FADA e as exigências guardam do que o cadastro de Configuração dá hoje.
/// Cada leitura de cadastro e cada comando que resolve o código usam estas, para que o rascunho e a configuração por documento
/// copiem o mesmo.
/// </summary>
internal static class CopiaDosCadastrosDasVagas
{
    internal static OfertaDeCursoCitada Oferta(OfertaCursoView oferta) => new(
        oferta.Id,
        oferta.Codigo,
        oferta.CursoNome,
        oferta.CursoGrau,
        oferta.UnidadeOfertanteNome,
        oferta.CidadeDoLocalDeOferta,
        oferta.RegimeDeTurno,
        oferta.Turnos,
        oferta.VagasAnuaisAutorizadas,
        oferta.GrupoAreaEnem?.Codigo,
        oferta.GrupoAreaEnem?.Rotulo);

    internal static ModalidadeNoCadastro Modalidade(ModalidadeView view) => IdentificacaoDaModalidade(view) with
    {
        ComposicaoOrigemCodigo = view.ComposicaoOrigem,
        RegraRemanejamento = view.RegraRemanejamento is { } regra ? CatalogoDe<RegraRemanejamentoModalidade>.Obter(regra) : null,
        RemanejamentoDestino = view.RemanejamentoDestino,
        RemanejamentoPar = view.RemanejamentoPar,
        RemanejamentoFallback = view.RemanejamentoFallback,
        AcaoQuandoIndeferido = view.AcaoQuandoIndeferido,
    };

    private static ModalidadeNoCadastro IdentificacaoDaModalidade(ModalidadeView view) => new()
    {
        Id = view.Id,
        Codigo = view.Codigo,
        Nome = view.Nome,
        Descricao = view.Descricao,
        NaturezaLegal = CodigoReconhecido<NaturezaLegalModalidade>(view.NaturezaLegal),
        ComposicaoVagas = CodigoReconhecido<ComposicaoVagasModalidade>(view.ComposicaoVagas),
        RegraDeAplicabilidade = view.RegraDeAplicabilidade,
        BaseLegal = view.BaseLegal ?? string.Empty,
    };

    internal static Result<ReferenciaReservaDemograficaSnapshot> ReferenciaDemografica(ReferenciaReservaDemograficaView view) =>
        ReferenciaReservaDemograficaSnapshot.Criar(
            view.Id, view.CensoReferencia, view.PpiPercentual, view.QuilombolaPercentual, view.PcdPercentual, view.BaseLegal);

    internal static OpcaoDeAtendimentoCitada Condicao(CondicaoAtendimentoView view) => new(view.Id, view.Codigo, view.Nome);

    internal static OpcaoDeAtendimentoCitada Recurso(RecursoAcessibilidadeView view) => new(view.Id, view.Codigo, view.Nome);

    internal static OpcaoDeAtendimentoCitada Deficiencia(TipoDeficienciaView view) => new(view.Id, view.Codigo, view.Nome);

    internal static CopiaDoTipoDeDocumento TipoDeDocumento(TipoDocumentoView tipo) =>
        new(tipo.Id, tipo.Codigo, tipo.Nome, tipo.Categoria, Protecao(tipo))
        {
            PadraoDeArquivo = PadraoDeArquivo(tipo),
        };

    internal static ProtecaoDoDocumento Protecao(TipoDocumentoView tipo) =>
        new(tipo.Protecao.Classificacao, tipo.Protecao.Finalidade, tipo.Protecao.HipoteseLegal);

    internal static PadraoDeArquivoDoTipo PadraoDeArquivo(TipoDocumentoView tipo)
    {
        List<string> aceitos = [];
        List<string> foraDoEnvio = [];
        foreach (FormatoDoTipoView formato in tipo.PadraoDeArquivo.Formatos)
        {
            if (CatalogoDe<FormatoPermitido>.TentarObter(formato.Codigo, out _)) aceitos.Add(formato.Codigo);
            else foraDoEnvio.Add($"{formato.Codigo} — {formato.Nome}");
        }
        return new(aceitos, foraDoEnvio, tipo.PadraoDeArquivo.TamanhoMaximoBytes);
    }

    internal static BaseLegalCongelada BaseLegalDoFada(BaseLegalDoFadaView baseLegal) => new(
        baseLegal.Id,
        baseLegal.Codigo,
        baseLegal.TipoInstrumento,
        baseLegal.Identificacao,
        baseLegal.Descricao,
        [.. baseLegal.Municipios.Select(static municipio => (municipio.CodigoIbge, municipio.Nome, municipio.Uf))]);

    private static TEnum? CodigoReconhecido<TEnum>(string codigo)
        where TEnum : struct, Enum =>
        CatalogoDe<TEnum>.TentarObter(codigo, out TEnum valor) ? valor : null;
}
