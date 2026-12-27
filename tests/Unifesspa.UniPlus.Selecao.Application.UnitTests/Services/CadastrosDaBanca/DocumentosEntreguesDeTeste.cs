namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using System.Globalization;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os documentos que o teste apresenta nos envios de uma inscrição, com os arquivos deles, como a banca os lê.</summary>
internal sealed class DocumentosEntreguesDeTeste
{
    private static readonly DateTimeOffset Instante = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _inscricaoId;
    private readonly List<ApresentacaoDeDocumento> _documentos = [];
    private readonly List<ArquivoDaApresentacao> _arquivos = [];
    private readonly Dictionary<Guid, Guid[]> _listados = [];

    private int _numerados;

    internal DocumentosEntreguesDeTeste(Guid inscricaoId)
    {
        _inscricaoId = inscricaoId;
        Repositorio.ListarArquivosDaInscricaoAsync(default, default)
            .ReturnsForAnyArgs(_ => (IReadOnlyList<ArquivoDaApresentacao>)[.. _arquivos]);
        Repositorio.ObterArquivoAsync(default, default).ReturnsForAnyArgs(chamada => _arquivos.Find(arquivo => arquivo.Id == chamada.Arg<Guid>()));
        Repositorio.ObterApresentacaoAsync(default, default).ReturnsForAnyArgs(chamada => _documentos.Find(documento => documento.Id == chamada.Arg<Guid>()));
    }

    internal IDocumentoDaInscricaoRepository Repositorio { get; } = Substitute.For<IDocumentoDaInscricaoRepository>();

    /// <summary>Apresenta o documento no envio, com um arquivo por situação informada; a recusa e a verificação em curso não o entregam.</summary>
    internal ArquivoDaApresentacao[] Entregar(Guid preenchimentoId, DocumentoExigido exigencia, string? membro, params SituacaoDoArquivoDoCandidato[] situacoes)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(
            _inscricaoId, preenchimentoId, exigencia, membro is null ? null : CenarioDosDadosAnalisados.Familia, membro).Value!;
        _documentos.Add(documento);
        ArquivoDaApresentacao[] arquivos = [.. (situacoes.Length == 0 ? [SituacaoDoArquivoDoCandidato.Verificado] : situacoes)
            .Select((situacao, posicao) => Arquivo(DocumentoDoArquivo.DoPreenchimento(documento.Id), exigencia, situacao, posicao))];
        _arquivos.AddRange(arquivos);
        return arquivos;
    }

    /// <summary>
    /// A pessoa troca o documento por um arquivo novo. O anterior fica preservado quando já constava do que ela apresentou, e se apaga
    /// quando não constava.
    /// </summary>
    internal ArquivoDaApresentacao Trocar(Guid preenchimentoId, DocumentoExigido exigencia, bool preservaOAnterior)
    {
        ApresentacaoDeDocumento anterior = _documentos.Single(documento => documento.ExigenciaId == exigencia.Id);
        foreach (ArquivoDaApresentacao arquivo in _arquivos.Where(arquivo => arquivo.ApresentacaoId == anterior.Id).ToArray())
        {
            if (preservaOAnterior) arquivo.Retirar(anterior);
            else _arquivos.Remove(arquivo);
        }
        _documentos.Remove(anterior);

        return Entregar(preenchimentoId, exigencia, membro: null).Single();
    }

    /// <summary>Apresenta o documento com um arquivo de mesmo conteúdo que outro já entregue.</summary>
    internal ArquivoDaApresentacao EntregarCopia(Guid preenchimentoId, DocumentoExigido exigencia, ArquivoDaApresentacao original)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(
            _inscricaoId, preenchimentoId, exigencia, grupoCodigo: null, membroId: null).Value!;
        _documentos.Add(documento);
        ArquivoDaApresentacao copia = Arquivo(DocumentoDoArquivo.DoPreenchimento(documento.Id), exigencia,
            SituacaoDoArquivoDoCandidato.Verificado, posicao: 0, original.HashSha256);
        _arquivos.Add(copia);

        return copia;
    }

    /// <summary>Um arquivo verificado que a pessoa acrescentou depois do envio e ainda não enviou.</summary>
    internal ArquivoDaApresentacao AcrescentarSemEnviar(DocumentoExigido exigencia)
    {
        ArquivoDaApresentacao arquivo = Arquivo(
            DocumentoDoArquivo.DaCorrecaoPendente(Guid.CreateVersion7()), exigencia, SituacaoDoArquivoDoCandidato.Verificado, 0);
        _arquivos.Add(arquivo);
        return arquivo;
    }

    /// <summary>Diz o que o comprovante lista. O comprovante de que nada se diz lista todos os arquivos verificados.</summary>
    internal void Listar(Guid comprovanteId, params ArquivoDaApresentacao[] arquivos) =>
        _listados[comprovanteId] = [.. arquivos.Select(static arquivo => arquivo.Id)];

    internal DocumentosDosEnvios Dos(IReadOnlyCollection<Guid> envios, IReadOnlyCollection<Guid> comprovantes)
    {
        ApresentacaoDeDocumento[] documentos = [.. _documentos.Where(documento => envios.Contains(documento.PreenchimentoId))];
        return new(documentos, [.. _arquivos.Where(arquivo => documentos.Any(documento => documento.Id == arquivo.ApresentacaoId))],
            [.. comprovantes.Select(Comprovados)]);
    }

    internal static DocumentoDoComprovante DoComprovante(ApresentacaoDeDocumento documento, string hashSha256) =>
        new(documento.ExigenciaId, "DOCUMENTO", "Documento", true, "ATENDIDO", documento.MembroId, null, [new(hashSha256, 2048, "PDF")]);

    private DocumentosComprovados Comprovados(Guid comprovanteId)
    {
        bool declarado = _listados.TryGetValue(comprovanteId, out Guid[]? listados);
        return new(_inscricaoId, [.. _arquivos
            .Where(arquivo => arquivo.ApresentacaoId is not null && arquivo.Situacao == SituacaoDoArquivoDoCandidato.Verificado
                && (!declarado || listados!.Contains(arquivo.Id)))
            .Select(arquivo => DoComprovante(_documentos.Single(documento => documento.Id == arquivo.ApresentacaoId), arquivo.HashSha256!))]);
    }

    private ArquivoDaApresentacao Arquivo(DocumentoDoArquivo documento, DocumentoExigido exigencia, SituacaoDoArquivoDoCandidato situacao,
        int posicao, string? resumo = null)
    {
        RelogioFixo relogio = new(Instante.AddMinutes(posicao));
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(
            documento, _inscricaoId, exigencia, "application/pdf", 2048, relogio, TimeSpan.FromMinutes(5)).Value!;
        arquivo.Confirmar("\"etag\"", relogio).IsSuccess.Should().BeTrue();
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado) arquivo.RegistrarVerificado(2048, resumo ?? Resumo(_numerados++), FormatoPermitido.Pdf);
        if (situacao == SituacaoDoArquivoDoCandidato.Recusado) arquivo.RegistrarRecusa(Enum.GetValues<MotivoDeRecusaDoArquivo>()[^1]);
        arquivo.Situacao.Should().Be(situacao);
        return arquivo;
    }

    private static string Resumo(int numero) => numero.ToString("x64", CultureInfo.InvariantCulture);
}
