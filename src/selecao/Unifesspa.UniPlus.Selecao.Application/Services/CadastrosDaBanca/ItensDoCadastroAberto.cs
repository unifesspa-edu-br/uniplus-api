namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Os documentos de um cadastro aberto, o envio mais recente desta convocação e o valor dos dados analisados.</summary>
internal sealed record ItensDoCadastro(IReadOnlyList<ItemDoCadastroDto> Itens, DateTimeOffset? EnviadoEm, DadosAnalisadosLidos DadosLidos);

/// <summary>
/// Monta os documentos que o cadastro aberto mostra: os das exigências que a versão da chamada liga à etapa da banca e os que ela só
/// confere. O que não pode ser aberto sai sem arquivo, tamanho nem data.
/// </summary>
public sealed class ItensDoCadastroAberto(DocumentosDoCadastro documentos)
{
    /// <summary>Quem chama já conferiu que a pessoa pode abrir o cadastro.</summary>
    internal async Task<Result<ItensDoCadastro>> ListarAsync(
        Guid avaliacaoId, CadastroNaVersao cadastro, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        CadastroALer pedido = new(avaliacaoId, cadastro, ExigenciasDaBanca.De(cadastro.Versao.Configuracao, cadastro.Banca));
        Result<IReadOnlyDictionary<Guid, DocumentosEDadosDoCadastro>> lidos = await documentos
            .ObterAsync([pedido], leitor, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<ItensDoCadastro>.Failure(lidos.Error!)
            : Result<ItensDoCadastro>.Success(Montar(pedido, lidos.Value![avaliacaoId]));
    }

    private static ItensDoCadastro Montar(CadastroALer pedido, DocumentosEDadosDoCadastro lido)
    {
        HashSet<Guid> aDecidir = [.. lido.ParaAAnalise(pedido.Cadastro.Banca.EtapaProcessoId, pedido.AvaliacaoId)
            .ADecidir.Select(static item => item.ItemId)];
        return new([.. lido.Documentos.Select(documento => Item(documento, pedido, aDecidir))], lido.EnviadoEm, lido.DadosLidos);
    }

    private static ItemDoCadastroDto Item(DocumentoDoCadastro documento, CadastroALer pedido, HashSet<Guid> aDecidir)
    {
        Guid itemId = ItemDaAnalise.IdentificadorDe(pedido.AvaliacaoId, documento.Exigencia.Id, documento.OcorrenciaId);
        SituacaoDaEntrega situacao = Situacao(documento);
        bool soParaConferir = pedido.Exigencias.SoParaConferir.Contains(documento.Exigencia.Id);
        ItemDoCadastroDto item = DaExigencia(documento, situacao, soParaConferir) with { ItemId = aDecidir.Contains(itemId) ? itemId : null };
        return situacao == SituacaoDaEntrega.Entregue ? ComOsArquivos(item, documento) : item;
    }

    private static ItemDoCadastroDto DaExigencia(DocumentoDoCadastro documento, SituacaoDaEntrega situacao, bool soParaConferir) => new()
    {
        Exigencia = new(documento.Exigencia.Id, documento.Exigencia.TipoDocumentoNome),
        Pessoa = documento.RotuloDaPessoa is { } rotulo ? new(documento.OcorrenciaId!, rotulo) : null,
        FormularioCodigo = documento.Exigencia.FormularioCodigo.Valor,
        Obrigatoria = documento.Exigencia.Obrigatorio,
        Dispensada = documento.Dispensada,
        Indefinida = documento.Indefinida,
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
