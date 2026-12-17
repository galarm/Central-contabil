namespace CentralContabil.Servidor.Infra;

/// <summary>Erro "esperado": a mensagem pode ser mostrada ao usuário.</summary>
public sealed class ErroValidacao(string mensagem) : Exception(mensagem);

/// <summary>Sem acesso (ou não existe — não revelamos qual).</summary>
public sealed class ErroAcesso(string mensagem = "Você não tem acesso a esta empresa.") : Exception(mensagem);

public sealed class NaoEncontrado(string mensagem = "Não encontrado.") : Exception(mensagem);
