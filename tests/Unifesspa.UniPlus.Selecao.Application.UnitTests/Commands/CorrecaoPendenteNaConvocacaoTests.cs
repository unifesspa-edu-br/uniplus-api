namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoRascunhoDaConvocacao;

/// <summary>Os arquivos alterados depois do envio do formulário de uma convocação.</summary>
public sealed class CorrecaoPendenteNaConvocacaoTests
{
    private static readonly (string?, string) Prazo = (null, FormularioProcessoErrorCodes.EnvioForaDoPrazo);

    private static readonly (string?, string) OutraConvocacao = (null, PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao);

    private readonly CenarioDoEnvioNaConvocacao _cenario = new();

    [Fact(DisplayName = "Depois do envio, o arquivo novo vai para a correção pendente, e não para o documento enviado")]
    public async Task Iniciar_FormularioEnviado_GuardaNaCorrecaoPendente()
    {
        _cenario.EnviarNestaConvocacao();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> aceito = await _cenario.IniciarAsync(_cenario.Laudo.Id);

        aceito.IsSuccess.Should().BeTrue(aceito.Error?.Message);
        await _cenario.Correcoes.Received(1).GravarAsync(
            Arg.Is<CorrecoesDaInscricao>(c => c.Novas.Single().PreenchimentoId == _cenario.PreenchimentoProprio), Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).AdicionarDocumentoDaCorrecaoAsync(
            Arg.Is<ApresentacaoDaCorrecaoPendente>(d => d.ExigenciaId == _cenario.Laudo.Id), Arg.Any<CancellationToken>());
        await _cenario.Documentos.Received(1).AdicionarArquivoAsync(
            Arg.Is<ArquivoDaApresentacao>(a => a.ApresentacaoId == null && a.ApresentacaoDaCorrecaoPendenteId != null), Arg.Any<CancellationToken>());
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarApresentacaoAsync(default!, default);
        await _cenario.Convocacao.Preenchimentos.DidNotReceiveWithAnyArgs().ObterOuCriarAsync(default, default!, default!, default);
    }

    [Theory(DisplayName = "A pessoa do grupo ainda não gravada só recebe arquivo depois do envio do formulário")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Iniciar_PessoaNaoGravada_SoDepoisDoEnvio(bool enviado)
    {
        if (enviado)
        {
            _cenario.EnviarNestaConvocacao();
        }

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarAsync(_cenario.Certidao.Id, "irmao");

        resultado.Errors.Select(static e => e.Error.Code).Should()
            .Equal(enviado ? [] : new[] { DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida });
        await _cenario.Documentos.Received(enviado ? 1 : 0).AdicionarDocumentoDaCorrecaoAsync(
            Arg.Is<ApresentacaoDaCorrecaoPendente>(d => d.MembroId == "irmao"), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Depois do envio, a ocorrência em branco continua recusada na exigência que se repete")]
    public async Task Iniciar_SemOcorrencia_Recusa()
    {
        _cenario.EnviarNestaConvocacao();

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarAsync(_cenario.Certidao.Id, " ");

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida);
    }

    [Fact(DisplayName = "Retirar um arquivo enviado só o marca na correção pendente")]
    public async Task Remover_ArquivoEnviado_MarcaARetirada()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoVerificado(_cenario.Laudo);
        _cenario.EnviarNestaConvocacao();

        (await _cenario.RemoverAsync(arquivo.Id)).IsSuccess.Should().BeTrue();

        await _cenario.Correcoes.Received(1).GravarAsync(
            Arg.Is<CorrecoesDaInscricao>(c => c.Novas.Single().ArquivosRetirados.Single() == arquivo.Id), Arg.Any<CancellationToken>());
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
        await _cenario.ArquivosAApagar.DidNotReceiveWithAnyArgs().AgendarLimpezaAsync(default!, default, default);
    }

    [Fact(DisplayName = "Retirar um arquivo acrescentado depois do envio o apaga e agenda a limpeza")]
    public async Task Remover_ArquivoAcrescentado_Apaga()
    {
        _cenario.EnviarNestaConvocacao();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoAcrescentado(_cenario.Laudo);

        (await _cenario.RemoverAsync(arquivo.Id)).IsSuccess.Should().BeTrue();

        await _cenario.Documentos.Received(1).RemoverArquivoAsync(arquivo, Arg.Any<CancellationToken>());
        await _cenario.ArquivosAApagar.ReceivedWithAnyArgs(1).AgendarLimpezaAsync(default!, default, default);
    }

    [Fact(DisplayName = "Enviado em outra convocação, o início soma essa recusa ao prazo e ao que o pedido tem de errado")]
    public async Task Iniciar_EnviadoEmOutra_SomaAsRecusas()
    {
        _cenario.Convocacao.JaEnviado = true;
        _cenario.Convocacao.Agora = Fim.AddDays(1);

        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await _cenario.IniciarAsync(
            _cenario.Certidao.Id, "irmao", tipoDeMidia: "image/png");

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(Prazo, OutraConvocacao,
            ("ocorrenciaId", DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida),
            ("tipoDeMidia", DocumentoDaInscricaoErrorCodes.FormatoNaoAceitoPelaExigencia));
        await NadaAlteradoAsync();
    }

    [Fact(DisplayName = "Enviado em outra convocação, a confirmação soma essa recusa ao prazo e à situação do arquivo")]
    public async Task Confirmar_EnviadoEmOutra_SomaAsRecusas()
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente();
        _cenario.Convocacao.JaEnviado = true;
        _cenario.Convocacao.Agora = Fim.AddDays(1);

        (Result<ArquivoDaApresentacaoDto> resposta, _) = await _cenario.ConfirmarAsync(arquivo.Id, etag: " ");

        resposta.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            Prazo, OutraConvocacao, (null, DocumentoDaInscricaoErrorCodes.ETagObrigatorio));
        await NadaAlteradoAsync();
    }

    [Theory(DisplayName = "Enviado em outra convocação, a remoção é recusada, junto do prazo quando ele também passou")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remover_EnviadoEmOutra_Recusa(bool foraDoPrazo)
    {
        ArquivoDaApresentacao arquivo = _cenario.ArquivoVerificado(_cenario.Laudo);
        _cenario.Convocacao.JaEnviado = true;
        _cenario.Convocacao.Agora = foraDoPrazo ? Fim.AddDays(1) : Inicio.AddDays(2);

        Result resultado = await _cenario.RemoverAsync(arquivo.Id);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should()
            .Equal(foraDoPrazo ? [Prazo, OutraConvocacao] : new[] { OutraConvocacao });
        await NadaAlteradoAsync();
    }

    [Fact(DisplayName = "Enviado em outra convocação, a tela não oferece enviar nem remover arquivo")]
    public async Task Previa_EnviadoEmOutra_SemAcoes()
    {
        _cenario.ArquivoVerificado(_cenario.Laudo);
        _cenario.Convocacao.JaEnviado = true;

        DocumentoDaInscricaoDto laudo = await LaudoAsync();

        laudo.Acoes.PodeEnviarArquivo.Should().BeFalse();
        laudo.Arquivos.Should().ContainSingle().Which.Acoes.PodeRemover.Should().BeFalse();
    }

    [Fact(DisplayName = "O que outra convocação acrescentou depois do envio dela não aparece nesta")]
    public async Task Previa_CorrecaoDeOutraConvocacao_NaoAparece()
    {
        _cenario.Convocacao.JaEnviado = true;
        _cenario.ArquivoAcrescentado(_cenario.Laudo, correcaoDeOutraConvocacao: Guid.CreateVersion7());

        (await LaudoAsync()).Arquivos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O arquivo acrescentado depois do envio aparece marcado como da correção pendente")]
    public async Task Previa_ArquivoAcrescentado_Marcado()
    {
        _cenario.EnviarNestaConvocacao();
        _cenario.ArquivoAcrescentado(_cenario.Laudo);

        ArquivoDaApresentacaoDto arquivo = (await LaudoAsync()).Arquivos.Should().ContainSingle().Subject;

        arquivo.DaCorrecaoPendente.Should().BeTrue();
        arquivo.Acoes.PodeRemover.Should().BeTrue();
    }

    private async Task<DocumentoDaInscricaoDto> LaudoAsync() => (await _cenario.AvaliarNaTelaAsync()).Value!.Fases
        .SelectMany(static fase => fase.Documentos).Single(d => d.ExigenciaId == _cenario.Laudo.Id);

    private async Task NadaAlteradoAsync()
    {
        await _cenario.Convocacao.Inscricoes.DidNotReceiveWithAnyArgs().TentarAvancarRevisaoAsync(default, default, default, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().AdicionarArquivoAsync(default!, default);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().RemoverArquivoAsync(default!, default);
        await _cenario.Convocacao.UnidadeDeTrabalho.DidNotReceiveWithAnyArgs().SalvarAlteracoesAsync(default);
    }
}
