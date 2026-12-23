namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>O que o formulário de convocação tinha enviado antes da gravação e o que fica enviado depois dela.</summary>
public sealed class PreenchimentoGravadoDaConvocacaoTests
{
    private readonly PreenchimentoDoFormularioRecord _registro = new() { Id = Guid.NewGuid(), FaseChave = "fase_habilitacao" };

    [Fact(DisplayName = "No primeiro envio, o rascunho guardado não conta como enviado antes, e tudo o que fica conta depois")]
    public void Copiar_PrimeiroEnvio_NadaEnviadoAntes()
    {
        _registro.Situacao = SituacaoDoPreenchimento.Rascunho;
        PreenchimentoGravadoDaConvocacao gravado = new(_registro, Linhas(Resposta("Pescadora")), Linhas(Resposta("Pescadora")));

        _registro.Situacao = SituacaoDoPreenchimento.Enviado;

        gravado.EnviadosAntes.PorChave.Should().BeEmpty();
        gravado.EnviadosDepois().PorChave.Should().ContainSingle();
    }

    [Fact(DisplayName = "No reenvio, o valor anterior continua o mesmo depois que a gravação altera a linha no lugar")]
    public void Copiar_Reenvio_ConservaOValorAnterior()
    {
        _registro.Situacao = SituacaoDoPreenchimento.Enviado;
        RespostaDaInscricaoRecord doBanco = Resposta("Pescadora");
        PreenchimentoGravadoDaConvocacao gravado = new(_registro, Linhas(doBanco), Linhas(Resposta("Agricultora")));

        doBanco.ValorTexto = "Agricultora";

        gravado.EnviadosAntes.PorChave.Values.Single().EmClaro!.Value.GetString().Should().Be("Pescadora");
        gravado.EnviadosDepois().PorChave.Values.Single().EmClaro!.Value.GetString().Should().Be("Agricultora");
    }

    [Fact(DisplayName = "A resposta da pessoa mantida no grupo aponta para o identificador dela no banco")]
    public void Copiar_PessoaMantida_UsaOIdentificadorDoBanco()
    {
        _registro.Situacao = SituacaoDoPreenchimento.Enviado;
        OcorrenciaDeGrupoDaInscricaoRecord doBanco = Mae();
        LinhasDaInscricao atuais = Linhas();
        atuais.Ocorrencias.Add(doBanco);
        RespostaDaInscricaoRecord resposta = Resposta("Pescadora");
        LinhasDaInscricao desejadas = Linhas(resposta);
        desejadas.Ocorrencias.Add(Mae());
        PreenchimentoGravadoDaConvocacao gravado = new(_registro, atuais, desejadas);

        resposta.OcorrenciaId = doBanco.Id;

        KeyValuePair<ChaveDaRespostaNoHistorico, ValorEnviado> valor = gravado.EnviadosDepois().PorChave.Single();
        valor.Key.MembroId.Should().Be("mae");
        valor.Value.OcorrenciaId.Should().Be(doBanco.Id);
    }

    private static OcorrenciaDeGrupoDaInscricaoRecord Mae() => new() { Id = Guid.NewGuid(), GrupoCodigo = "FAMILIA", MembroId = "mae" };

    private LinhasDaInscricao Linhas(params RespostaDaInscricaoRecord[] respostas) => new([.. respostas], [], [], [], [_registro]);

    private RespostaDaInscricaoRecord Resposta(string valor) => new()
    {
        PreenchimentoId = _registro.Id,
        DadoCodigo = "OCUPACAO",
        Origem = OrigemDaResposta.Informada,
        Tipo = TipoDoValorDeResposta.Texto,
        ValorTexto = valor,
    };
}
