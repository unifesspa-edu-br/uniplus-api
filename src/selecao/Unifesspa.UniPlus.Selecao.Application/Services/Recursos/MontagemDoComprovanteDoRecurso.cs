namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta o comprovante de uma versão do recurso para a própria pessoa.</summary>
public sealed class MontagemDoComprovanteDoRecurso(
    IComprovanteDaInscricaoRepository comprovantes, IProcessoSeletivoRepository processos, IDocumentosDoRecurso documentos,
    DocumentosAReenviarDaPessoa aReenviar, IntegrantesDaFamiliaNaChamada integrantes, TimeProvider relogio)
{
    private static readonly JsonElement SemResposta = JsonSerializer.SerializeToElement<object?>(null);

    public async Task<ComprovanteDoRecursoDto> MontarAsync(RecursoLido lido, VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lido);
        ArgumentNullException.ThrowIfNull(versao);
        ComprovanteInscricao inscricao = await ObterComprovanteDaInscricaoAsync(lido, cancellationToken).ConfigureAwait(false);
        string processo = await processos.ObterNomeAsync(lido.Inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false) ?? string.Empty;
        IReadOnlyList<DocumentoDoComprovanteDoRecursoDto> anexos = await DocumentosAsync(lido, versao, cancellationToken).ConfigureAwait(false);

        return new ComprovanteDoRecursoDto(
            lido.Inscricao.Estado.NumeroInscricao!, PreferenciaDoNome.NomeDeExibicao(inscricao.Respostas) ?? string.Empty, processo,
            lido.Resultado.Ato.TipoNome, versao.Numero, Vale: versao.Numero == lido.Recurso.VersaoAtual.Numero, versao.ApresentadaEm, versao.HashIntegridade,
            [.. lido.Recurso.DecisoesNaVersao(versao.Numero).Select(static decisao => decisao.TipoDeDecisao.Rotulo())],
            Secoes(lido.Resultado, versao),
            TermosEDocumentosDoComprovante.Termos(lido.Resultado.Envelope.Configuracao.Coleta, versao.Conteudo.Aceites),
            anexos);
    }

    private async Task<IReadOnlyList<DocumentoDoComprovanteDoRecursoDto>> DocumentosAsync(
        RecursoLido lido, VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        ArquivosDoRecurso arquivos = await documentos
            .ListarArquivosDoPrazoAsync(lido.Inscricao.Id, lido.Resultado.Prazo.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> pessoas = await PessoasDosDocumentosAsync(lido, versao, cancellationToken).ConfigureAwait(false);
        ConfiguracaoVigente? daChamada = pessoas.Count == 0 ? null : await aReenviar.VersaoDaChamadaAsync(lido.Resultado, cancellationToken).ConfigureAwait(false);
        RegrasDeComprovacaoDaVersao? regras = daChamada is null ? null : ExigenciasDoRecurso.RegrasDe(daChamada.Configuracao.Exigencias);

        return ProjecaoDosDocumentosDoRecurso.DaVersao(versao, arquivos, lido.Resultado.Prazo, pessoas, regras, relogio.GetUtcNow());
    }

    // Só o recurso de um resultado de chamada tem documento de outra pessoa da família.
    private async Task<IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> PessoasDosDocumentosAsync(
        RecursoLido lido, VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        if (versao.Conteudo.Documentos.All(static documento => documento.OcorrenciaId is null))
        {
            return new Dictionary<(string Grupo, string OcorrenciaId), string>();
        }

        ConfiguracaoVigente daChamada = await aReenviar.VersaoDaChamadaAsync(lido.Resultado, cancellationToken).ConfigureAwait(false);

        return await integrantes
            .TitulosAsync(lido.Inscricao.Id, lido.Resultado.ChamadaId!.Value, daChamada, VisaoDoComprovante.Titular, cancellationToken, versao.ApresentadaEm).ConfigureAwait(false);
    }

    private async Task<ComprovanteInscricao> ObterComprovanteDaInscricaoAsync(RecursoLido lido, CancellationToken cancellationToken) =>
        await comprovantes.ObterPorIdAsync(lido.Inscricao.Id, lido.Recurso.ComprovanteInscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"O recurso {lido.Recurso.Id} aponta um comprovante que a inscrição não tem.");

    private static IReadOnlyList<DTOs.Comprovantes.SecaoDoComprovanteDto> Secoes(ResultadoRecorrivel resultado, VersaoDoRecurso versao)
    {
        ConteudoDoRecurso conteudo = versao.Conteudo;
        Dictionary<string, JsonElement> respostas = PerguntasApresentadas(resultado, versao)
            .ToDictionary(static codigo => codigo, codigo => conteudo.Respostas.GetValueOrDefault(codigo, SemResposta), StringComparer.Ordinal);

        return ItensDoComprovante.Secoes(
            respostas, conteudo.Grupos, DadosDaVersao.DosFormularios(resultado.Envelope, [resultado.Formulario]), FormaDoIdentificador.Completo);
    }

    // A pergunta que o formulário escondeu por condição nunca foi vista pela pessoa e não aparece como sem resposta.
    private static IEnumerable<string> PerguntasApresentadas(ResultadoRecorrivel resultado, VersaoDoRecurso versao)
    {
        RegrasDoFormularioDoRecurso regras = RegrasDoFormularioDoRecurso.De(resultado).Value
            ?? throw new InvalidOperationException($"O formulário do recurso da versão {resultado.Versao.Id} do edital não pode ser avaliado.");
        EnvioDasRespostas envio = new(versao.ApresentadaEm, TimeZoneInfo.FindSystemTimeZoneById(resultado.Envelope.FusoHorario));

        return regras.Avaliar(versao.Conteudo.Respostas, versao.Conteudo.Grupos, envio).Itens
            .Where(static item => item.Visivel == Ternario.Verdadeiro).Select(static item => item.DadoCodigo);
    }
}
