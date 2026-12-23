namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Como a pessoa reconhece cada item pedido, pela versão do edital da chamada e pelo que ela enviou.</summary>
internal sealed class NomesDosItensPedidos(Inscricao inscricao, ConvocacaoDaPessoa convocacao, IReadOnlyList<ComprovanteInscricao> emitidos)
{
    private readonly DadosDaVersao _dados = DadosDaVersao.DosFormularios(
        convocacao.Versao.Lida, [.. convocacao.Formularios.Select(static formulario => formulario.Formulario)]);
    private readonly IReadOnlyList<GrupoDoProcesso> _gruposDaVersao = DadosDaVersao.DosFormularios(
        convocacao.Versao.Lida, [.. convocacao.Versao.Lida.Configuracao.Coleta.Formularios]).Grupos;

    internal ItemPedidoDaPessoaDto Identificar(ItemPedidoDaPessoaDto item, ItemEntregue entregue)
    {
        ItemDoPedido pedido = entregue.Item;
        ComprovanteInscricao[] doMaisProvavel = [.. Primeiro(entregue.Conferido)];
        return item with
        {
            Nome = pedido.ExigenciaId is { } exigencia ? Documento(exigencia, doMaisProvavel) : Dado(pedido.DadoCodigo!),
            Documento = pedido.ExigenciaId is { } doArquivo ? new(doArquivo) : null,
            Dado = pedido.DadoCodigo is { } codigo ? new(codigo, pedido.OcorrenciaId is null ? null : Grupo(codigo)) : null,
            Pessoa = pedido.OcorrenciaId is { } ocorrencia ? new(ocorrencia, Titulo(pedido, ocorrencia, doMaisProvavel)) : null,
        };
    }

    // O envio conferido primeiro; os demais, do mais recente ao mais antigo, para o item que ele não trazia.
    private IEnumerable<ComprovanteInscricao> Primeiro(ComprovanteInscricao? conferido) =>
        emitidos.OrderByDescending(comprovante => comprovante.Id == conferido?.Id).ThenByDescending(static comprovante => comprovante.Instante);

    private string Documento(Guid exigenciaId, ComprovanteInscricao[] enviados) =>
        enviados.SelectMany(static comprovante => comprovante.Documentos)
            .FirstOrDefault(documento => documento.ExigenciaId == exigenciaId)?.Nome
        ?? convocacao.Versao.Lida.Configuracao.Exigencias.DocumentosExigidos
            .FirstOrDefault(exigencia => exigencia.Id == exigenciaId)?.TipoDocumentoNome
        ?? "Documento";

    private string Dado(string codigo) => _dados.Coletados.TryGetValue(codigo, out DadoDoProcesso? dado)
        ? dado.Rotulo
        : _dados.Grupos.SelectMany(static grupo => grupo.Subitens.Values).FirstOrDefault(sub => sub.Codigo == codigo)?.Rotulo ?? codigo;

    private string? Grupo(string dadoCodigo) =>
        _dados.Grupos.FirstOrDefault(grupo => grupo.Subitens.ContainsKey(dadoCodigo))?.Codigo;

    private string Titulo(ItemDoPedido pedido, string ocorrenciaId, ComprovanteInscricao[] enviados)
    {
        string? grupo = pedido.DadoCodigo is { } codigo
            ? _gruposDaVersao.FirstOrDefault(g => g.Subitens.ContainsKey(codigo))?.Codigo
            : GrupoDaExigencia(pedido.ExigenciaId);
        ComprovanteInscricao? comAPessoa = enviados.FirstOrDefault(comprovante =>
            grupo is not null && comprovante.Grupos.TryGetValue(grupo, out IReadOnlyList<OcorrenciaDeGrupoInscricao>? pessoas)
                && pessoas.Any(ocorrencia => ocorrencia.Id == ocorrenciaId));
        return comAPessoa is not null && grupo is not null
            && TitulosDasOcorrencias.Dos(_gruposDaVersao, new(inscricao, comAPessoa, convocacao.Versao.Lida, VisaoDoComprovante.Titular))
                .TryGetValue((grupo, ocorrenciaId), out string? titulo)
                ? titulo : "Integrante";
    }

    private string? GrupoDaExigencia(Guid? exigenciaId) => exigenciaId is { } id
        ? ExigenciaDaInscricao.Localizar(RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(
            convocacao.Versao.Lida.Configuracao.Exigencias.RegrasDeComprovacao), id)?.GrupoRepetido
        : null;
}
