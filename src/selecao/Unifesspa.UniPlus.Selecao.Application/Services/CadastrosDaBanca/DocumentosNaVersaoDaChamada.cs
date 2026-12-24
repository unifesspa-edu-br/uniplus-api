namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se apurou dos documentos e dos dados de um cadastro.</summary>
/// <param name="Etapa">O que a etapa analisa.</param>
/// <param name="Rotulos">Como a banca identifica cada pessoa dos grupos, pelo grupo e pela ocorrência.</param>
/// <param name="Respostas">O que a pessoa candidata declarou e a etapa analisa.</param>
/// <param name="Calculados">Os dados que a etapa analisa com o valor usado na avaliação, de cada pessoa.</param>
internal sealed record DocumentosApurados(DocumentosDaEtapa Etapa, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> Rotulos,
    RespostasAnalisadas Respostas, IReadOnlyList<CalculadosDaPessoa> Calculados)
{
    /// <returns>Nulo quando o documento é de exigência que não se repete por pessoa.</returns>
    internal string? RotuloDe(DocumentoAvaliado documento) =>
        documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia } ? Rotulos[(grupo, ocorrencia)] : null;
}

/// <summary>
/// Os documentos e os dados que a banca analisa, avaliados na versão da configuração que a chamada segue, com os formulários já enviados
/// cujas respostas a etapa usa.
/// </summary>
internal sealed class DocumentosNaVersaoDaChamada
{
    private const string PessoaCandidata = "Pessoa candidata";

    private readonly ContextoDaVersaoFixada _contexto;
    private readonly DadosQueAEtapaAnalisa _daEtapa;
    private readonly DadosCitadosNaVersaoFixada _dados;

    /// <param name="contexto">O contexto da versão que a chamada segue, para a oferta de curso e os formulários enviados.</param>
    /// <param name="daEtapa">O que a banca analisa nessa versão.</param>
    internal DocumentosNaVersaoDaChamada(ContextoDaVersaoFixada contexto, DadosQueAEtapaAnalisa daEtapa)
    {
        _contexto = contexto;
        _daEtapa = daEtapa;
        _dados = new(contexto, daEtapa.CitacoesDosDocumentos(contexto.Configuracao.Definicao));
    }

    /// <summary>Se algum dado se calcula de uma data de referência, que vem das versões divulgadas.</summary>
    internal bool CalculaDadoDeData => _dados.CalculaDadoDeData;

    /// <summary>As respostas de que a avaliação depende: só elas se leem.</summary>
    internal RespostasPedidas Pedidas => _dados.Pedidas;

    internal Result<DocumentosApurados> Avaliar(CadastroLido cadastro, RespostasLidas respostas,
        EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas)
    {
        DadosResolvidosDaInscricao resolvidos = _dados.Resolver(respostas, envio, datas,
            ModalidadeDoCandidato.SoAModalidade(cadastro.Encaminhamento.ModalidadeDeOrigemCodigo));
        Result<DocumentosDaEtapa> apurado = _daEtapa.ApurarComDocumentos(resolvidos.FormularioAvaliado, cadastro.Arquivos.Apresentacoes);
        return apurado.IsFailure
            ? Result<DocumentosApurados>.Failure(apurado.Error!)
            : Result<DocumentosApurados>.Success(new(apurado.Value!, Rotulos(respostas.Formulario.Preenchimento.Grupos),
                RespostasAnalisadas.De(respostas.Formulario.Preenchimento, apurado.Value!.Dados),
                CalculadosDaPessoa.Analisados(resolvidos.FormularioAvaliado, apurado.Value!.Dados, respostas.Formulario.Derivados)));
    }

    private Dictionary<(string Grupo, string OcorrenciaId), string> Rotulos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> respondidos) =>
        _contexto.Configuracao.Definicao.Paginas.SelectMany(static pagina => pagina.Grupos)
            .Where(grupo => respondidos.ContainsKey(grupo.Codigo)).DistinctBy(static grupo => grupo.Codigo)
            .SelectMany(grupo => TitulosDasOcorrencias.Do(grupo.IncluiCandidato, respondidos[grupo.Codigo], PessoaCandidata)
                .Select(titulada => (Chave: (grupo.Codigo, titulada.Ocorrencia.Id), titulada.Titulo)))
            .ToDictionary(static rotulo => rotulo.Chave, static rotulo => rotulo.Titulo);
}
