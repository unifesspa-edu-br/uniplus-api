namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class RecursoFavoravelDeTeste
{
    internal static JulgamentoDeRecurso Decidir(Guid processoId, Guid inscricaoId, DecisaoContestada contestada)
    {
        JulgamentoDeRecurso julgamento = JulgamentoDeRecurso.Abrir(processoId, inscricaoId, contestada, BancaDeTeste.Dia(0));
        julgamento.Encaminhar(Guid.CreateVersion7(), Guid.CreateVersion7(), BancaDeTeste.Dia(1));
        (AtuacaoNoJulgamento presidencia, Guid proposta) = Votar(julgamento);
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(
            contestada.TipoDeDecisao.Codigo(), "FAVORAVEL", "Recurso favorável", null, SentidoDoMotivo.Favoravel)).ValorEsperado();
        MotivoDeDecisaoDoProcesso escolhido = MotivoDeDecisaoDoProcesso.Copiar(processoId, contestada.Lugar, motivo, 1, null);
        julgamento.Decidir(presidencia, new(proposta, motivo.Id, "Fundamento de teste"), new([escolhido], ContestaFaltaDeEnvio: false),
            TextoSensivelCifrado.Reidratar([1]))
            .IsSuccess.Should().BeTrue();
        return julgamento;
    }

    private static (AtuacaoNoJulgamento Presidencia, Guid Proposta) Votar(JulgamentoDeRecurso julgamento)
    {
        BancaDeTeste banca = new(julgamento.EncaminhamentoAtual!.BancaId);
        DesignacaoNaBanca presidente = banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        DesignacaoNaBanca integrante = banca.Titular("integrante");
        AtuacaoNoJulgamento presidencia = Atuacao(banca, presidente);
        Guid proposta = julgamento.Propor(presidencia).ValorEsperado().Id;
        julgamento.Votar(presidencia, proposta, SentidoDoMotivo.Favoravel).IsSuccess.Should().BeTrue();
        julgamento.Votar(Atuacao(banca, integrante), proposta, SentidoDoMotivo.Favoravel).IsSuccess.Should().BeTrue();
        julgamento.Encerrar(presidencia, proposta).IsSuccess.Should().BeTrue();
        return (presidencia, proposta);
    }

    private static AtuacaoNoJulgamento Atuacao(BancaDeTeste banca, DesignacaoNaBanca pessoa) =>
        new(new(pessoa.Pessoa, banca.LugaresNoDia(2), JulgamentoDecididoDeTeste.Regra(), BancaDeTeste.Dia(2)),
            new(BancaDeTeste.Dia(1), DocumentosPorConcluir: 0));
}
