namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Monta o comprovante de uma versão do recurso para a própria pessoa.</summary>
public sealed class MontagemDoComprovanteDoRecurso(IComprovanteDaInscricaoRepository comprovantes, IProcessoSeletivoRepository processos)
{
    private static readonly JsonElement SemResposta = JsonSerializer.SerializeToElement<object?>(null);

    public async Task<ComprovanteDoRecursoDto> MontarAsync(RecursoLido lido, VersaoDoRecurso versao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lido);
        ArgumentNullException.ThrowIfNull(versao);
        ComprovanteInscricao inscricao = await comprovantes
            .ObterPorIdAsync(lido.Inscricao.Id, lido.Recurso.ComprovanteInscricaoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"O recurso {lido.Recurso.Id} aponta um comprovante que a inscrição não tem.");
        string processo = await processos.ObterNomeAsync(lido.Inscricao.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false) ?? string.Empty;
        ConteudoDoRecurso conteudo = versao.Conteudo;

        return new ComprovanteDoRecursoDto(
            lido.Inscricao.Estado.NumeroInscricao!, PreferenciaDoNome.NomeDeExibicao(inscricao.Respostas) ?? string.Empty, processo,
            lido.Resultado.Ato.TipoNome, versao.Numero, Vale: versao.Numero == lido.Recurso.VersaoAtual.Numero, versao.ApresentadaEm, versao.HashIntegridade,
            [.. lido.Recurso.DecisoesNaVersao(versao.Numero).Select(static decisao => decisao.TipoDeDecisao.Rotulo())],
            Secoes(lido.Resultado, versao),
            TermosEDocumentosDoComprovante.Termos(lido.Resultado.Envelope.Configuracao.Coleta, conteudo.Aceites));
    }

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
