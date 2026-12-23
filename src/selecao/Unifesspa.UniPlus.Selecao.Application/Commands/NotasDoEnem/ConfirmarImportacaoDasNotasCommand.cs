namespace Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

/// <summary>A presidência da banca confirma que a importação das notas do ENEM da etapa terminou.</summary>
/// <param name="AtoAutorizado">A banca e a versão publicada em que o acesso foi decidido.</param>
public sealed record ConfirmarImportacaoDasNotasCommand(Guid ProcessoSeletivoId, Guid EtapaProcessoId, AtoAutorizadoDaBanca AtoAutorizado)
    : ICommand<Result<RegistroDaImportacaoConfirmada>>;
