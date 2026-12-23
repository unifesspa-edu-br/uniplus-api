namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// Os documentos de um cadastro aberto, como a consulta os mostra, com a leitura de que saíram. O registro do parecer usa a mesma
/// leitura, para que o que a pessoa vê, o que ela decide e o <c>ETag</c> saiam do mesmo lugar.
/// </summary>
/// <param name="AvaliacaoId">O cadastro.</param>
/// <param name="Itens">Os documentos como a consulta os mostra.</param>
/// <param name="Analise">Os documentos que cabe à banca decidir.</param>
/// <param name="Lido">Os documentos lidos, o valor dos dados analisados e os comprovantes que valem.</param>
internal sealed record ItensDoCadastro(
    Guid AvaliacaoId, IReadOnlyList<ItemDoCadastroDto> Itens, ItensDaAnalise Analise, DocumentosEDadosDoCadastro Lido)
{
    /// <summary>As respostas que dispensaram documentos; nulo para a banca que não as recebe.</summary>
    internal IReadOnlyList<RespostaQueDispensouDto>? RespostasQueDispensaram { get; init; }

    /// <summary>O envio mais recente de um formulário desta convocação; nulo quando nenhum foi enviado.</summary>
    internal DateTimeOffset? EnviadoEm => Lido.EnviadoEm;

    /// <summary>O identificador do item de um documento deste cadastro.</summary>
    internal Guid ItemDe(DocumentoDoCadastro documento) =>
        ItemDaAnalise.IdentificadorDe(AvaliacaoId, documento.Exigencia.Id, documento.OcorrenciaId);

    /// <summary>Os itens com documento entregue que quem consulta não pode abrir.</summary>
    internal IReadOnlyCollection<Guid> ItensSemAcesso() => [.. Lido.Documentos.Where(static documento => documento.SemAcesso).Select(ItemDe)];

    /// <summary>Os itens cujo documento quem consulta pode abrir, entregue ou não.</summary>
    internal IReadOnlyCollection<Guid> ItensAbriveis() =>
        [.. Lido.Documentos.Where(static documento => documento.AcessoPermitido).Select(ItemDe)];
}

/// <summary>
/// Monta os documentos que o cadastro aberto mostra: os das exigências que a versão da chamada liga à etapa da banca e os que ela só
/// confere. O que não pode ser aberto sai sem arquivo, tamanho nem data.
/// </summary>
public sealed class ItensDoCadastroAberto(DocumentosDoCadastro documentos)
{
    /// <summary>Quem chama já conferiu que a pessoa pode abrir o cadastro.</summary>
    internal async Task<Result<ItensDoCadastro>> ListarAsync(
        Guid avaliacaoId, CadastroNaVersao cadastro, DecisaoPermitida decisao, CancellationToken cancellationToken)
    {
        CadastroALer pedido = new(avaliacaoId, cadastro, ExigenciasDaBanca.De(cadastro.Versao.Configuracao, cadastro.Banca));
        Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>> lidos = await documentos
            .ObterAsync([pedido], decisao, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<ItensDoCadastro>.Failure(lidos.Error!)
            : Result<ItensDoCadastro>.Success(Montar(pedido, lidos.Value![avaliacaoId]));
    }

    private static ItensDoCadastro Montar(CadastroALer pedido, DocumentosEDadosDoCadastro lido)
    {
        ItensDaAnalise analise = lido.ParaAAnalise(pedido.Cadastro.Banca, pedido.AvaliacaoId);
        Dictionary<Guid, ItemDaAnalise> aDecidir = analise.ADecidir.ToDictionary(static item => item.ItemId);
        DadosDaVersao versao = DadosDaVersao.DosFormularios(pedido.Cadastro.Versao.Lida, [.. pedido.Cadastro.Versao.Configuracao.Coleta.Formularios]);
        return new(pedido.AvaliacaoId, [.. lido.Documentos.Select(documento => Item(documento, pedido, aDecidir) with
            { DadosComprovados = documento.Comprovados?.ComoAparecem(versao, lido.DadosLidos) })], analise, lido)
        {
            RespostasQueDispensaram = RespostasQueDispensaramDoCadastro.Montar(pedido.Cadastro.Versao, versao, lido),
        };
    }

    private static ItemDoCadastroDto Item(DocumentoDoCadastro documento, CadastroALer pedido, Dictionary<Guid, ItemDaAnalise> aDecidir)
    {
        ItemDaAnalise? aAnalisar = aDecidir.GetValueOrDefault(
            ItemDaAnalise.IdentificadorDe(pedido.AvaliacaoId, documento.Exigencia.Id, documento.OcorrenciaId));
        SituacaoDaEntrega situacao = Situacao(documento);
        bool soParaConferir = pedido.Exigencias.SoParaConferir.Contains(documento.Exigencia.Id);
        ItemDoCadastroDto item = DaExigencia(documento, situacao, soParaConferir) with
        {
            ItemId = aAnalisar?.ItemId,
            PedeDataDeEmissao = aAnalisar is { PedeDataDeEmissao: true },
            PedeDataDeVencimento = aAnalisar is { PedeDataDeVencimento: true },
        };
        return situacao == SituacaoDaEntrega.Entregue ? ComOsArquivos(item, documento) : item;
    }

    private static ItemDoCadastroDto DaExigencia(DocumentoDoCadastro documento, SituacaoDaEntrega situacao, bool soParaConferir) => new()
    {
        Exigencia = new(documento.Exigencia.Id, documento.Exigencia.TipoDocumentoNome),
        Pessoa = documento.Pessoa,
        FormularioCodigo = documento.Exigencia.FormularioCodigo.Valor,
        FormatosAceitos = [.. documento.Exigencia.FormatosPermitidos.Restricao().Select(static formato => formato.Codigo())],
        Obrigatoria = documento.Exigencia.Obrigatorio,
        Dispensada = documento.Dispensada,
        Indefinida = documento.Indefinida,
        VinculoNaoVerificado = documento.VinculoNaoVerificado,
        SoParaConferir = soParaConferir,
        Situacao = CodigoComRotulo<SituacaoDaEntrega>.De(situacao),
    };

    private static SituacaoDaEntrega Situacao(DocumentoDoCadastro documento)
    {
        if (!documento.ConteudoPrecisaSerJulgado) return SituacaoDaEntrega.NaoEntregue;
        return documento.SemAcesso ? SituacaoDaEntrega.EntregueSemAcesso : SituacaoDaEntrega.Entregue;
    }

    private static ItemDoCadastroDto ComOsArquivos(ItemDoCadastroDto item, DocumentoDoCadastro documento) => item with
    {
        Arquivos = [.. documento.Arquivos.Select(static arquivo => new ArquivoDoItemDto(
            arquivo.Id, arquivo.Rotulo, CodigoComRotulo<FormatoPermitido>.De(arquivo.Formato), arquivo.TamanhoBytes))],
        Envio = new(documento.Comprovante!.Instante),
    };
}
