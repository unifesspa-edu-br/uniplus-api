namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed record ParecerVigenteDaApuracaoDto(
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.decisoes_da_homologacao.resultado")] CodigoComRotulo<ResultadoDaDecisaoDaHomologacao> Resultado,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.decisoes_da_homologacao.motivo_id")] Guid MotivoId,
    [property: ProtegidoComo(ClassificacaoDeProtecao.Interno, Fonte = "selecao.decisoes_da_homologacao.decidido_em")] DateTimeOffset DecididoEm);
