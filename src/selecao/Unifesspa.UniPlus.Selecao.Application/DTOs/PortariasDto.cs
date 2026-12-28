namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma análise a que a portaria se aplica.</summary>
public sealed record AnaliseDaPortariaDto(Guid AnaliseId, Guid FaseId, Guid? EtapaId, string Nome);

/// <summary>Uma portaria na lista, sem dado pessoal.</summary>
/// <param name="QuantidadeDePessoas">Pessoas não retiradas das análises que quem consulta alcança.</param>
/// <param name="NumeroEDataPodemMudar">Falso depois da primeira banca confirmada com a portaria.</param>
public sealed record PortariaNaListaDto(
    Guid Id,
    string Numero,
    DateOnly? Data,
    IReadOnlyList<AnaliseDaPortariaDto> Analises,
    int QuantidadeDePessoas,
    bool NumeroEDataPodemMudar);

public sealed record PortariaCadastradaDto(Guid Id);

/// <summary>Para onde enviar o PDF do termo, com <c>Content-Type: application/pdf</c>, e até quando.</summary>
public sealed record EnvioDoTermoDto(Guid TermoId, Uri Url, DateTimeOffset ExpiraEm);

/// <summary>A situação do termo da pessoa: código estável e rótulo para a tela.</summary>
public sealed record SituacaoDoTermoDto(string Codigo, string Rotulo);

/// <summary>A pessoa que passou a constar na portaria.</summary>
public sealed record PessoaIncluidaDto(Guid Id, string Nome, SituacaoDoTermoDto? SituacaoDoTermo)
{
    public override string ToString() => $"{nameof(PessoaIncluidaDto)} {{ Id = {Id} }}";
}

/// <summary>Endereço de leitura do termo, por poucos minutos.</summary>
public sealed record EnderecoDoTermoDto(Uri Url, DateTimeOffset ExpiraEm);

/// <summary>Uma banca em que a pessoa está, desta portaria ou de outra.</summary>
/// <param name="AnaliseId">A primeira banca declarada da análise, que a identifica; não é o <paramref name="BancaId"/>.</param>
public sealed record BancaDaPessoaDto(
    Guid BancaId,
    string Nome,
    Guid? PortariaId,
    Guid AnaliseId,
    Guid FaseId,
    Guid? EtapaId,
    CodigoComRotulo<EstadoDaDesignacaoNaBanca> Situacao,
    CodigoComRotulo<TitularidadeNaBanca> Titularidade,
    CodigoComRotulo<FuncaoNaBanca> Funcao,
    IReadOnlyList<PeriodoDeTrabalhoDaBancaDto> PeriodosDeTrabalho);

/// <summary>Uma pessoa da portaria, com o contato, o termo e as bancas em que está.</summary>
public sealed record PessoaDaPortariaDto(
    Guid Id,
    string Nome,
    string? Telefone,
    string? Email,
    SituacaoDoTermoDto? SituacaoDoTermo,
    CodigoComRotulo<MotivoDeRecusaDoArquivo>? MotivoDaRecusaDoTermo,
    bool PodeSerEscolhida,
    DateTimeOffset? RetiradaEm,
    IReadOnlyList<BancaDaPessoaDto> Bancas)
{
    public override string ToString() => $"{nameof(PessoaDaPortariaDto)} {{ Id = {Id} }}";
}

/// <summary>A portaria com as pessoas das análises que quem consulta alcança.</summary>
public sealed record PortariaDto(
    Guid Id,
    string Numero,
    DateOnly? Data,
    IReadOnlyList<AnaliseDaPortariaDto> Analises,
    bool NumeroEDataPodemMudar,
    IReadOnlyList<PessoaDaPortariaDto> Pessoas);
