namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

public sealed class ResultadoDeQuemNaoEnviouTests
{
    private static readonly LugarDaDecisao Habilitacao = LugarDaDecisao.DaFase(Guid.CreateVersion7());

    [Fact(DisplayName = "Sem motivo cadastrado, nenhum motivo sai")]
    public void Motivos_SemCadastro_Vazio() =>
        ResultadoDeQuemNaoEnviou.Motivos([], [Habilitacao]).Should().BeEmpty();

    [Fact(DisplayName = "Com motivo de falta de envio no lugar da análise, saem os cadastrados, na ordem do código")]
    public void Motivos_ComCadastro_OsDoEdital()
    {
        MotivoDeDecisaoDoProcesso[] daVersao = [Escolhido(Habilitacao, "B", "SEM_ENVIO"), Escolhido(Habilitacao, "A", "SEM_ENVIO")];

        ResultadoDeQuemNaoEnviou.Motivos(daVersao, [Habilitacao]).Should().Equal(
            new MotivoDeQuemNaoEnviou("A", "Motivo A", daVersao[1].MotivoDeDecisaoOrigemId),
            new MotivoDeQuemNaoEnviou("B", "Motivo B", daVersao[0].MotivoDeDecisaoOrigemId));
    }

    [Fact(DisplayName = "Motivo de outra fase ou sem a subclassificação de falta de envio não serve")]
    public void Motivos_DeOutroLugarOuDaBanca_Vazio()
    {
        MotivoDeDecisaoDoProcesso[] daVersao =
        [
            Escolhido(LugarDaDecisao.DaFase(Guid.CreateVersion7()), "OUTRA_FASE", "SEM_ENVIO"),
            Escolhido(Habilitacao, "ILEGIVEL", subclassificacao: null),
        ];

        ResultadoDeQuemNaoEnviou.Motivos(daVersao, [Habilitacao]).Should().BeEmpty();
    }

    private static MotivoDeDecisaoDoProcesso Escolhido(LugarDaDecisao lugar, string codigo, string? subclassificacao)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(
            TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), codigo, $"Motivo {codigo}", subclassificacao, SentidoDoMotivo.Desfavoravel)).Value!;

        return MotivoDeDecisaoDoProcesso.Copiar(Guid.CreateVersion7(), lugar, origem, versaoDeEntrada: 1, justificativa: null);
    }
}
