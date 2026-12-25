namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se leu de um cadastro antes das respostas.</summary>
/// <param name="Pedido">O cadastro pedido.</param>
/// <param name="Inscricao">A inscrição, sem dado pessoal.</param>
/// <param name="OfertaCursoId">A oferta de curso para a qual a pessoa foi convocada.</param>
/// <param name="Envios">Os envios que valem para o cadastro.</param>
/// <param name="Arquivos">Os arquivos dos documentos vigentes.</param>
internal sealed record CadastroLido(
    CadastroALer Pedido, ResumoDaInscricaoDoProcesso Inscricao, Guid OfertaCursoId, EnviosDoCadastro Envios, ArquivosDoCadastro Arquivos)
{
    internal EncaminhamentoDaConvocacao Encaminhamento => Pedido.Cadastro.Encaminhamento;

    /// <summary>Os dados da pessoa que não vêm das respostas dela, os mesmos com que o envio se avaliou.</summary>
    internal Dictionary<string, DadoResolvido> DadosConhecidos =>
        DadosConhecidosDaConvocacao.De(Encaminhamento.ModalidadeDeOrigemCodigo, Envios.Vinculo);
}

/// <summary>Lê de uma vez, para vários cadastros, a inscrição, a oferta da convocação, os envios e os documentos. Não autoriza.</summary>
public sealed class LeituraDosCadastros(IInscricaoRepository inscricoes, IConvocacaoReader convocacoes, ILeitorDosEnviosDasInscricoes leitor)
{
    /// <summary>Quem chama já decidiu e registrou o acesso. O que falta de um cadastro interrompe a leitura de todos.</summary>
    internal Task<IReadOnlyList<CadastroLido>> LerAsync(IReadOnlyCollection<CadastroALer> pedidos, CancellationToken cancellationToken) =>
        LerComAsync(pedidos, ListarDocumentosAsync, cancellationToken);

    /// <summary>A mesma leitura sem os documentos, para quem só precisa das respostas.</summary>
    internal Task<IReadOnlyList<CadastroLido>> LerSemDocumentosAsync(IReadOnlyCollection<CadastroALer> pedidos, CancellationToken cancellationToken) =>
        LerComAsync(pedidos, static (_, _) => Task.FromResult(new DocumentosDosEnvios([], [], [])), cancellationToken);

    private Task<DocumentosDosEnvios> ListarDocumentosAsync(EnviosDasInscricoes envios, CancellationToken cancellationToken) =>
        leitor.ListarDocumentosAsync(
            [.. envios.Formularios.Select(static formulario => formulario.PreenchimentoId)],
            [.. envios.MaisRecentesDeCadaEnvio().Select(static comprovante => comprovante.Id)],
            cancellationToken);

    private async Task<IReadOnlyList<CadastroLido>> LerComAsync(IReadOnlyCollection<CadastroALer> pedidos,
        Func<EnviosDasInscricoes, CancellationToken, Task<DocumentosDosEnvios>> lerDocumentos, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao[] encaminhamentos = [.. pedidos.Select(static pedido => pedido.Cadastro.Encaminhamento)];
        Dictionary<Guid, ResumoDaInscricaoDoProcesso> resumos = await ResumosAsync(encaminhamentos, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, Guid> ofertas = await convocacoes.OfertasDeCursoAsync(
            [.. encaminhamentos.Select(static encaminhamento => encaminhamento.ConvocacaoId)], cancellationToken).ConfigureAwait(false);
        EnviosDasInscricoes envios = await leitor.ListarAsync([.. resumos.Keys], cancellationToken).ConfigureAwait(false);
        DocumentosDosEnvios documentos = await lerDocumentos(envios, cancellationToken).ConfigureAwait(false);
        return [.. pedidos.Select(pedido => Montar(pedido, resumos, ofertas, (envios, documentos)))];
    }

    private async Task<Dictionary<Guid, ResumoDaInscricaoDoProcesso>> ResumosAsync(
        EncaminhamentoDaConvocacao[] encaminhamentos, CancellationToken cancellationToken)
    {
        Dictionary<Guid, ResumoDaInscricaoDoProcesso> resumos = [];
        foreach (IGrouping<Guid, Guid> doProcesso in encaminhamentos.ToLookup(static e => e.ProcessoSeletivoId, static e => e.InscricaoId))
        {
            foreach (ResumoDaInscricaoDoProcesso resumo in await inscricoes
                .ObterResumosAsync(doProcesso.Key, [.. doProcesso.Distinct()], new(false, false), cancellationToken).ConfigureAwait(false))
            {
                resumos[resumo.Id] = resumo;
            }
        }
        return resumos;
    }

    private static CadastroLido Montar(CadastroALer pedido, Dictionary<Guid, ResumoDaInscricaoDoProcesso> resumos,
        IReadOnlyDictionary<Guid, Guid> ofertas, (EnviosDasInscricoes Envios, DocumentosDosEnvios Documentos) lidos)
    {
        EncaminhamentoDaConvocacao encaminhamento = pedido.Cadastro.Encaminhamento;
        if (!resumos.TryGetValue(encaminhamento.InscricaoId, out ResumoDaInscricaoDoProcesso? inscricao)
            || !ofertas.TryGetValue(encaminhamento.ConvocacaoId, out Guid ofertaCursoId))
        {
            throw new InvalidOperationException(
                $"A inscrição ou a convocação {encaminhamento.ConvocacaoId} do cadastro {pedido.AvaliacaoId} não foi encontrada.");
        }

        ConfiguracaoPublicada configuracao = pedido.Cadastro.Versao.Configuracao;
        Guid etapaId = pedido.Cadastro.Banca.EtapaProcessoId;
        return new(pedido, inscricao, ofertaCursoId,
            new(lidos.Envios, inscricao.Id, encaminhamento.ConvocacaoId, FormulariosAlcancadosPelaEtapa.De(configuracao, etapaId),
                FormulariosAlcancadosPelaEtapa.ObrigatoriosDaFase(configuracao, etapaId)),
            new(lidos.Documentos, inscricao.Id, configuracao.Exigencias.DocumentosExigidos));
    }
}
