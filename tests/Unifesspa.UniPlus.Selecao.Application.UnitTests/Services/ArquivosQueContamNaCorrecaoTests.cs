namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;
using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ArquivosQueContamNaCorrecaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public void ApresentacoesVerificadas_UnicoArquivoRetirado_ExigenciaAusente()
    {
        Cenario cenario = Criar();
        cenario.Retirar(cenario.Enviado());
        cenario.Arquivos().ApresentacoesVerificadas().Should().BeEmpty();
    }

    [Fact]
    public void ApresentacoesVerificadas_FrenteRetiradaEVersoVerificado_ExigenciaAtendida()
    {
        Cenario cenario = Criar();
        cenario.Retirar(cenario.Enviado());
        cenario.Enviado();
        cenario.Arquivos().ApresentacoesVerificadas()[_cenario.Laudo.Id].Should().ContainSingle();
    }

    [Fact]
    public void ApresentacoesVerificadas_ArquivoDaCorrecaoVerificado_ExigenciaAtendida()
    {
        Cenario cenario = Criar();
        cenario.DaCorrecao();
        cenario.Arquivos().DosEnviados().ApresentacoesVerificadas()[_cenario.Laudo.Id].Should().ContainSingle();
    }

    [Fact]
    public void ApresentacoesVerificadas_EnviadoECorrecaoDaMesmaExigencia_ContaUmaApresentacao()
    {
        Cenario cenario = Criar();
        cenario.Enviado();
        cenario.DaCorrecao();
        cenario.Arquivos().ApresentacoesVerificadas()[_cenario.Laudo.Id].Should().ContainSingle();
        cenario.Arquivos().Verificados().Should().HaveCount(2);
    }

    [Fact]
    public void EmVerificacao_OutraOcorrenciaVerificadaNaCorrecao_ContinuaEmVerificacao()
    {
        Cenario cenario = Criar();
        cenario.DaCorrecao("pessoa-1");
        cenario.DaCorrecao("pessoa-2", verificado: false);
        cenario.Arquivos().EmVerificacao().Should().ContainSingle().Which.Should().Be((_cenario.Laudo.Id, "pessoa-2"));
    }

    [Fact]
    public void Verificados_ArquivoRetirado_ExcluiArquivo()
    {
        Cenario cenario = Criar();
        cenario.Retirar(cenario.Enviado());
        ArquivoDaApresentacao verso = cenario.Enviado();
        cenario.Arquivos().Verificados().Should().ContainSingle().Which.ArquivoId.Should().Be(verso.Id);
    }

    private Cenario Criar() => new(_cenario);

    [Fact]
    public void FormulariosComArquivoAlterado_ArquivoRetirado_IncluiFormulario()
    {
        Cenario cenario = Criar();
        cenario.Retirar(cenario.Enviado());
        cenario.Arquivos().FormulariosComArquivoAlterado().Should().ContainSingle().Which.Should().Be(_cenario.Laudo.FormularioCodigo.Valor);
    }

    [Fact]
    public void FormulariosComArquivoAlterado_ArquivoVerificadoNaCorrecao_IncluiFormulario()
    {
        Cenario cenario = Criar();
        cenario.DaCorrecao();
        cenario.Arquivos().FormulariosComArquivoAlterado().Should().ContainSingle().Which.Should().Be(_cenario.Laudo.FormularioCodigo.Valor);
    }

    [Fact]
    public void FormulariosComArquivoAlterado_ArquivoPendente_NaoIncluiFormulario()
    {
        Cenario cenario = Criar();
        cenario.PendenteDaCorrecao();
        cenario.Arquivos().FormulariosComArquivoAlterado().Should().BeEmpty();
    }

    [Fact]
    public async Task Ler_AlteracaoDepoisDoPrazo_MantemAvisoSemPermissao()
    {
        Cenario cenario = Criar();
        cenario.Retirar(cenario.Enviado());
        AlteracaoNaoEnviadaDto? aviso = await Servico(cenario.Inscricao, new RelogioFixo(DivulgacaoDeTeste.FimDoPeriodo.AddTicks(1))).LerAsync(cenario.Inscricao, cenario.Arquivos(), CancellationToken.None);
        aviso.Should().NotBeNull();
        aviso!.FormulariosComArquivoAlterado.Should().ContainSingle();
        aviso.PrazoParaEnviar!.Aberto.Should().BeFalse();
    }

    [Fact]
    public async Task Ler_SemArquivoAlterado_NaoMostraAviso()
    {
        Cenario cenario = Criar();
        cenario.Enviado();
        AlteracaoNaoEnviadaDto? aviso = await Servico(cenario.Inscricao, DivulgacaoDeTeste.Relogio).LerAsync(cenario.Inscricao, cenario.Arquivos(), CancellationToken.None);
        aviso.Should().BeNull();
    }

    [Fact]
    public async Task Ler_RascunhoComArquivoAlterado_NaoMostraAviso()
    {
        Cenario cenario = Criar();
        cenario.DaCorrecao();
        Inscricao rascunho = _cenario.Rascunho();
        AlteracaoNaoEnviadaDto? aviso = await Servico(rascunho, DivulgacaoDeTeste.Relogio).LerAsync(rascunho, cenario.Arquivos(), CancellationToken.None);
        aviso.Should().BeNull();
    }

    private static AlteracaoNaoEnviadaDaInscricao Servico(Inscricao inscricao, TimeProvider relogio)
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        (VersaoConfiguracao versao, ConfiguracaoPublicada configuracao) = DivulgacaoDeTeste.VersaoConforme(inscricao.ProcessoSeletivoId);
        DivulgacaoDeTeste.ConfigurarDivulgada(processos, codecs, versao, configuracao);
        return new AlteracaoNaoEnviadaDaInscricao(new PrazoDaCorrecaoDoComprovante(processos, codecs, DivulgacaoDeTeste.Fuso(), relogio));
    }

    private sealed class Cenario
    {
        private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario;
        private readonly Inscricao _inscricao;
        private readonly CorrecoesDaInscricao _correcoes;
        private readonly ApresentacaoDeDocumento _enviada;
        private readonly Guid _preenchimento;
        private readonly Dictionary<Guid, IDocumentoDaInscricao> _apresentacoes = [];
        private readonly List<ArquivoDaApresentacao> _arquivos = [];
        public Inscricao Inscricao => _inscricao;

        public Cenario(CenarioDosDocumentosDaInscricaoDeTeste cenario)
        {
            _cenario = cenario;
            _inscricao = cenario.ComFormularioEnviado();
            Guid preenchimento = Guid.NewGuid();
            _preenchimento = preenchimento;
            _correcoes = new CorrecoesDaInscricao(_inscricao.Id, new Dictionary<string, Guid> { [cenario.Laudo.FormularioCodigo.Valor] = preenchimento }, []);
            _enviada = ApresentacaoDeDocumento.Criar(_inscricao.Id, preenchimento, cenario.Laudo, null, null).Value!;
            _apresentacoes.Add(_enviada.Id, _enviada);
        }

        public ArquivoDaApresentacao Enviado() => Novo(DocumentoDoArquivo.DoPreenchimento(_enviada.Id), true);

        public ArquivoDaApresentacao DaCorrecao(string? membro = null, bool verificado = true)
        {
            CorrecaoPendente correcao = _correcoes.DoFormulario(_cenario.Laudo.FormularioCodigo.Valor, _inscricao.Formulario);
            ApresentacaoDaCorrecaoPendente apresentacao = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _cenario.Laudo, membro);
            _apresentacoes.Add(apresentacao.Id, apresentacao);
            return Novo(DocumentoDoArquivo.DaCorrecaoPendente(apresentacao.Id), verificado);
        }

        public void Retirar(ArquivoDaApresentacao arquivo) =>
            _correcoes.MarcarRetirada(_cenario.Laudo.FormularioCodigo.Valor, arquivo.Id, _inscricao.Formulario);

        public ArquivosDaInscricao Arquivos() => ArquivosDaInscricao.Criar(_apresentacoes, _arquivos, _correcoes, new Dictionary<Guid, string> { [_preenchimento] = _cenario.Laudo.FormularioCodigo.Valor }, null);

        public void PendenteDaCorrecao()
        {
            CorrecaoPendente correcao = _correcoes.DoFormulario(_cenario.Laudo.FormularioCodigo.Valor, _inscricao.Formulario);
            ApresentacaoDaCorrecaoPendente apresentacao = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, _cenario.Laudo, null);
            _apresentacoes.Add(apresentacao.Id, apresentacao);
            _arquivos.Add(ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(apresentacao.Id), _inscricao.Id,
                _cenario.Laudo, "application/pdf", 1024, DivulgacaoDeTeste.Relogio, TimeSpan.FromMinutes(15)).Value!);
        }

        private ArquivoDaApresentacao Novo(DocumentoDoArquivo documento, bool verificado)
        {
            ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(documento, _inscricao.Id, _cenario.Laudo,
                "application/pdf", 1024, DivulgacaoDeTeste.Relogio, TimeSpan.FromMinutes(15)).Value!;
            arquivo.Confirmar("\"etag\"", DivulgacaoDeTeste.Relogio);
            if (verificado) arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
            _arquivos.Add(arquivo);
            return arquivo;
        }
    }
}
