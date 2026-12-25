namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A candidata convocada que pede a verificação do vínculo, com um documento da habilitação que depende dele. Sem o teste dizer
/// outra coisa, nada está guardado e o sistema acadêmico não respondeu.
/// </summary>
internal sealed class CenarioDaVerificacaoDoVinculo
{
    internal CenarioDaVerificacaoDoVinculo(bool citaOVinculo = true)
    {
        Convocacao = new CenarioDoRascunhoDaConvocacao(citaOVinculo ? VersaoComDocumentoQueDependeDoVinculo() : null);
        Convocacao.ConvocacaoPedida = Convocacao.ConvocacaoId;
        Guardada(null);
        NaoResponder();
    }

    internal CenarioDoRascunhoDaConvocacao Convocacao { get; }

    internal IConsultaDoVinculoAtivo Consulta { get; } = Substitute.For<IConsultaDoVinculoAtivo>();

    /// <summary>A versão da habilitação com um documento exigido só de quem tem vínculo ativo.</summary>
    internal static EnvelopeReidratado VersaoComDocumentoQueDependeDoVinculo(bool formularioObrigatorio = true)
    {
        EnvelopeReidratado lida = CenarioDoRascunhoDaConvocacao.EnvelopeDoFormulario(formularioObrigatorio);
        return new EnvelopeReidratado(ComDocumento(lida.Configuracao), lida.Dados, lida.HashDocumento, lida.FusoHorario,
            retificacao: null, conformidade: null, lida.DadosDeCatalogo);
    }

    internal Task<Result<ConsultaDeVinculoDto>> VerificarAsync()
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(_ => Convocacao.Agora);
        VerificacaoDoVinculoNaConvocacao verificacao = new(Convocacao.Vinculos,
            new ConsultaDoVinculoPorChamada(new(Consulta, relogio), Convocacao.Vinculos, relogio), new RelogioDoEnvio(relogio, DivulgacaoDeTeste.Fuso()));
        return VerificarVinculoNaConvocacaoCommandHandler.Handle(new(Convocacao.ProcessoId, Convocacao.ConvocacaoPedida),
            Convocacao.Acesso(), verificacao, Convocacao.Usuario, CancellationToken.None);
    }

    internal void Guardada(VinculoVerificado? vinculo) => Convocacao.Vinculos
        .ObterAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
        .Returns(DaInscricao(vinculo));

    /// <param name="possui">O que o sistema acadêmico responde.</param>
    /// <param name="ficouGuardado">O que ficou guardado; sem ele, a própria resposta.</param>
    internal void Responder(bool possui, VinculoVerificado? ficouGuardado = null)
    {
        Consulta.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>())
            .Returns(new VinculosObtidos(new Dictionary<Cpf, bool> { [PersonasDeTeste.FernandaDrumond] = possui }));
        Convocacao.Vinculos.GuardarAsync(Arg.Any<ChamadaDaVerificacao>(), Arg.Any<IReadOnlyDictionary<Guid, bool>>(),
            Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(chamada =>
                DaInscricao(ficouGuardado ?? new VinculoVerificado(possui, chamada.Arg<DateTimeOffset>())));
    }

    /// <param name="guardadaDuranteAEspera">O que outro pedido guardou enquanto este esperava.</param>
    /// <param name="fimDaEspera">Que horas são quando a espera termina; sem ele, o relógio não anda.</param>
    internal void NaoResponder(VinculoVerificado? guardadaDuranteAEspera = null, DateTimeOffset? fimDaEspera = null) =>
        Consulta.ConsultarAsync(Arg.Any<IReadOnlyCollection<Cpf>>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Convocacao.Agora = fimDaEspera ?? Convocacao.Agora;
            if (guardadaDuranteAEspera is not null)
            {
                Guardada(guardadaDuranteAEspera);
            }

            return new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Desligada);
        });

    internal async Task SemConsultaNemGravacaoAsync()
    {
        await Consulta.DidNotReceiveWithAnyArgs().ConsultarAsync(default!, default);
        await Convocacao.Vinculos.DidNotReceiveWithAnyArgs().GuardarAsync(default!, default!, default, default);
    }

    private Dictionary<Guid, VinculoVerificado> DaInscricao(VinculoVerificado? vinculo) =>
        vinculo is null ? [] : new() { [Convocacao.InscricaoId] = vinculo };

    private static ConfiguracaoPublicada ComDocumento(ConfiguracaoPublicada conforme)
    {
        FormularioProcesso formulario = conforme.Coleta.Formularios[0];
        DocumentoExigido requerimento = DocumentoExigidoDeTeste.Novo().NaFase(formulario.FaseId!.Value).NoFormulario(formulario.Codigo)
            .Condicional([CondicaoGatilho.Criar(0, ExigenciasDoVinculoAtivo.CodigoDoDado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!])
            .Criar().Value!;
        return new ConfiguracaoPublicada(conforme.Cronograma, conforme.Avaliacao, conforme.Vagas,
            new ExigenciasDeclaradas([requerimento], [RegraDeComprovacao.CriarRegraDeDocumento(requerimento, 0).Value!]),
            conforme.Coleta, conforme.DivulgacaoETaxa, null);
    }
}
