namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.SalvarDeTeste;

public sealed class LeituraDaCorrecaoPendenteTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Obter_InscricaoEnviada_ProjetaRespostaDaVisao(bool comCorrecao)
    {
        (Inscricao inscricao, FluxoDaInscricaoDeTeste fluxo, CorrecoesDaInscricao correcoes) = Cenario();
        if (comCorrecao) AcrescentarCorrecao(inscricao, correcoes);
        fluxo.Correcoes.ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns(correcoes);
        Result<InscricaoDto> resultado = await fluxo.ObterAsync(new ObterInscricaoQuery(ProcessoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        if (comCorrecao) resultado.Value!.Formulario.Respostas["APELIDO"].GetString().Should().Be("Corrigido");
        else resultado.Value!.Formulario.Respostas.Should().NotContainKey("APELIDO");
        inscricao.Formulario.Preenchimento.Respostas.Should().NotContainKey("APELIDO");
        await fluxo.Correcoes.Received(1).ObterDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>());
    }

    private static void AcrescentarCorrecao(Inscricao inscricao, CorrecoesDaInscricao correcoes)
    {
        Dictionary<string, JsonElement> respostas = new(inscricao.Formulario.Preenchimento.Respostas) { ["APELIDO"] = JsonSerializer.SerializeToElement("Corrigido") };
        FormularioDaInscricao anterior = inscricao.Formulario;
        FormularioDaInscricao editado = FormularioDaInscricao.Reidratar(anterior.VersaoFormularioId, anterior.Preenchimento.ComRespostas(respostas),
            anterior.Derivados, anterior.DefinicoesDasRespostas, anterior.FormulariosDasRespostas);
        correcoes.Distribuir(editado, inscricao.Formulario);
    }

    private static (Inscricao, FluxoDaInscricaoDeTeste, CorrecoesDaInscricao) Cenario()
    {
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = MontarVersaoComItem(
            DadoColetadoDeTeste.Coletando("APELIDO", 0).ComRotulo("Apelido").DeTexto("LIVRE").Construir());
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(Inscricao.Iniciar(ProcessoId, PersonasDeTeste.KevinCarvalho,
            "conta-1", "https://issuer", versao.Id, ContextoDaVersaoFixadaResolver.Admitidas(configuracao)).Value!);
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(versao.Id, inscricao.Formulario.Preenchimento,
            inscricao.Formulario.Derivados, ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Definicoes,
            ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Formularios);
        inscricao = Inscricao.Reidratar(inscricao.Id, ProcessoId, inscricao.Titular, inscricao.Estado, formulario,
            inscricao.Revisao, new DatasDeGravacaoDaInscricao(inscricao.CreatedAt, inscricao.UpdatedAt));
        return MontarFluxo(inscricao, versao, configuracao);
    }

    private static (Inscricao, FluxoDaInscricaoDeTeste, CorrecoesDaInscricao) MontarFluxo(
        Inscricao inscricao, VersaoConfiguracao versao, ConfiguracaoPublicada configuracao)
    {
        IInscricaoRepository inscricoes = Substitute.For<IInscricaoRepository>();
        inscricoes.ObterAtivaPorProcessoECpfAsync(ProcessoId, inscricao.Titular.Cpf, Arg.Any<CancellationToken>()).Returns(inscricao);
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DivulgacaoDeTeste.ConfigurarVersao(processos, codecs, versao, configuracao);
        FluxoDaInscricaoDeTeste fluxo = new()
        {
            Inscricoes = inscricoes,
            Processos = processos,
            Codecs = codecs,
            Usuario = UsuarioComCpf(PersonasDeTeste.KevinCarvalho)
        };
        string codigo = ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Formularios.FormularioDoDado("APELIDO")!;
        return (inscricao, fluxo, new CorrecoesDaInscricao(inscricao.Id, new Dictionary<string, Guid> { [codigo] = Guid.NewGuid() }, []));
    }
}
