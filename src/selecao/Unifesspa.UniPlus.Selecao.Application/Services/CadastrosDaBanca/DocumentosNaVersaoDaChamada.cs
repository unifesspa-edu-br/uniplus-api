namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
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
    /// <summary>Quem é a pessoa candidata e, para a banca que as vê, quem é cada pessoa da família.</summary>
    internal required IdentificacaoNoCadastro Identificacao { get; init; }

    /// <summary>Os dados que cada documento comprova, pela exigência e pela pessoa; vazio enquanto não se sabe se a candidata passa pela etapa.</summary>
    internal required IReadOnlyDictionary<(Guid ExigenciaId, string? OcorrenciaId), DadosComprovadosPeloDocumento> Comprovados { get; init; }

    /// <returns>Nulo quando o documento é de exigência que não se repete por pessoa.</returns>
    internal PessoaDoItemDto? PessoaDe(DocumentoAvaliado documento) =>
        documento is { GrupoCodigo: { } grupo, OcorrenciaId: { } ocorrencia } ? PessoaDoGrupo((grupo, ocorrencia)) : null;

    /// <summary>Os documentos que uma resposta dispensou, com o que foi respondido; nulo para quem não os recebe.</summary>
    internal IReadOnlyList<DispensaLida>? Dispensas { get; init; }

    internal PessoaDoItemDto PessoaDoGrupo((string Grupo, string OcorrenciaId) pessoa)
    {
        IdentificacaoDoFamiliar? familiar = Identificacao.Familiares.GetValueOrDefault(pessoa);
        return new(pessoa.OcorrenciaId, Rotulos[pessoa]) { GrupoCodigo = pessoa.Grupo, Nome = familiar?.Nome, Cpf = familiar?.Cpf };
    }
}

/// <summary>
/// Os documentos e os dados que a banca analisa, avaliados na versão da configuração que a chamada segue, com os formulários já enviados
/// cujas respostas a etapa usa.
/// </summary>
internal sealed class DocumentosNaVersaoDaChamada
{
    /// <summary>Como a banca vê a ocorrência da própria pessoa candidata num grupo.</summary>
    internal const string PessoaCandidata = "Pessoa candidata";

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

    /// <summary>
    /// As respostas de que a avaliação depende, as que identificam as pessoas e as que os documentos comprovam: só elas se leem. As duas
    /// últimas ficam fora da avaliação, para que a falta de uma delas não deixe sem resposta a condição de um documento.
    /// </summary>
    internal RespostasPedidas Pedidas => RespostasPedidas.Unir([_dados.Pedidas, DaIdentificacao(), DosComprovados()]);

    private RespostasPedidas DaIdentificacao() => new(_daEtapa.DadosDeIdentificacao.ToHashSet(StringComparer.Ordinal),
        _daEtapa.CamposDosFamiliares.ToDictionary(static grupo => grupo.Key,
            static grupo => (IReadOnlySet<string>)new[] { grupo.Value.Nome, grupo.Value.Cpf }.OfType<string>().ToHashSet(StringComparer.Ordinal),
            StringComparer.Ordinal));

    private RespostasPedidas DosComprovados()
    {
        (string Dado, IReadOnlyList<string>? Grupos)[] comprovados = [.. _daEtapa.DadosComprovados.Values.SelectMany(static dados => dados)];
        return new(comprovados.Where(static comprovado => comprovado.Grupos is null).Select(static comprovado => comprovado.Dado).ToHashSet(StringComparer.Ordinal),
            comprovados.SelectMany(static comprovado => (comprovado.Grupos ?? []).Select(grupo => (Grupo: grupo, comprovado.Dado)))
                .GroupBy(static comprovado => comprovado.Grupo, static comprovado => comprovado.Dado, StringComparer.Ordinal)
                .ToDictionary(static grupo => grupo.Key, static grupo => (IReadOnlySet<string>)grupo.ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal));
    }

    internal Result<DocumentosApurados> Avaliar(CadastroLido cadastro, RespostasLidas respostas,
        EnvioDasRespostas? envio, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, IReadOnlyDictionary<string, DadoResolvido> daConvocacao)
    {
        DadosResolvidosDaInscricao resolvidos = _dados.Resolver(respostas, envio, datas, daConvocacao);
        IReadOnlySet<Guid> semVinculo = cadastro.Envios.Vinculo is null ? new HashSet<Guid>() : _contexto.Configuracao.RegrasDeComprovacao.Exigencias()
            .Where(documento => ExigenciasDoVinculoAtivo.Cita(documento) && cadastro.Envios.VinculoDe(documento.FormularioCodigo.Valor) is null)
            .Select(static documento => documento.Id).ToHashSet();
        Result<DocumentosDaEtapa> apurado = _daEtapa.ApurarComDocumentos(resolvidos.FormularioAvaliado, cadastro.Arquivos.Apresentacoes, semVinculo);
        return apurado.IsFailure
            ? Result<DocumentosApurados>.Failure(apurado.Error!)
            : Result<DocumentosApurados>.Success(Apurados(apurado.Value!, resolvidos, respostas));
    }

    private DocumentosApurados Apurados(DocumentosDaEtapa etapa, DadosResolvidosDaInscricao resolvidos, RespostasLidas respostas)
    {
        DocumentosApurados apurados = new(etapa, Rotulos(respostas.Formulario.Preenchimento.Grupos),
            RespostasAnalisadas.De(respostas.Formulario.Preenchimento, etapa.Dados),
            CalculadosDaPessoa.Analisados(resolvidos.FormularioAvaliado, etapa.Dados, respostas.Formulario.Derivados))
        {
            Identificacao = IdentificacaoNoCadastro.De(_daEtapa, respostas.Formulario.Preenchimento),
            Comprovados = Comprovados(etapa, respostas.Formulario),
        };
        return apurados with { Dispensas = DispensaLida.De(apurados, respostas.Formulario) };
    }

    private Dictionary<(Guid ExigenciaId, string? OcorrenciaId), DadosComprovadosPeloDocumento> Comprovados(DocumentosDaEtapa etapa, FormularioDaInscricao lido) =>
        (etapa.PublicoIndefinido ? [] : etapa.Documentos)
            .Select(documento => (Chave: (documento.Documento.Id, documento.OcorrenciaId), Dados: DadosComprovadosPeloDocumento.Do(documento, _daEtapa, lido)))
            .Where(static comprovado => comprovado.Dados is not null)
            .ToDictionary(static comprovado => comprovado.Chave, static comprovado => comprovado.Dados!);

    private Dictionary<(string Grupo, string OcorrenciaId), string> Rotulos(
        IReadOnlyDictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> respondidos) =>
        _contexto.Configuracao.Definicao.Paginas.SelectMany(static pagina => pagina.Grupos)
            .Where(grupo => respondidos.ContainsKey(grupo.Codigo)).DistinctBy(static grupo => grupo.Codigo)
            .SelectMany(grupo => TitulosDasOcorrencias.Do(grupo.IncluiCandidato, respondidos[grupo.Codigo], PessoaCandidata)
                .Select(titulada => (Chave: (grupo.Codigo, titulada.Ocorrencia.Id), titulada.Titulo)))
            .ToDictionary(static rotulo => rotulo.Chave, static rotulo => rotulo.Titulo);
}
