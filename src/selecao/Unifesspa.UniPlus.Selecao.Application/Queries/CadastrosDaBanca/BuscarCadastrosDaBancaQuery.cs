namespace Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Procura, entre os cadastros que a banca recebeu, pelo nome da pessoa candidata ou pelo número da inscrição.</summary>
public sealed record BuscarCadastrosDaBancaQuery(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca AtoAutorizado, PedidoDeBuscaNosCadastros Pedido)
    : IQuery<Result<ResultadoDaBuscaNosCadastrosDto>>;

/// <summary>O que se procura nos cadastros da banca; o texto vai no corpo, porque pode ser o nome de uma pessoa.</summary>
/// <param name="Termo">De 3 a 100 caracteres: com algarismo, um trecho do número da inscrição; sem algarismo, palavras do nome.</param>
/// <param name="Situacao">O código da situação do cadastro; sem ele, todas.</param>
/// <param name="Modalidade">O código da modalidade da convocação; sem ele, todas.</param>
/// <param name="ChamadaId">A chamada da convocação; sem ela, todas.</param>
/// <param name="AtribuidaAMim">Só os cadastros que estão com quem consulta.</param>
public sealed record PedidoDeBuscaNosCadastros(
    [property: ObrigatorioNoContrato] string? Termo,
    [property: AceitaCodigosDe<SituacaoDoCadastroNaBanca>] string? Situacao = null,
    string? Modalidade = null,
    Guid? ChamadaId = null,
    bool AtribuidaAMim = false)
{
    // A impressão padrão do registro levaria o texto procurado aos registros de execução.
    public override string ToString() => nameof(PedidoDeBuscaNosCadastros);
}
